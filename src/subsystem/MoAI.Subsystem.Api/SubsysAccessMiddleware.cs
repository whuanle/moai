using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoAI.Database;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem;

/// <summary>
/// 系统级接入协作面认证中间件：守护 /api/subsys/**（token 换取/刷新/公钥分发端点除外）.
/// 凭据唯一形态 = Bearer JWT 机器 token（mesh token，appid+密钥经 /api/subsys/token 换取），
/// 裸 appid 直连轨已下线；该 token 同时被各子系统开放面（/api/open/**）以 MoAI 公钥验签接受.
/// 每次请求回数据库实时解析（停用 403/删除或 appid 不匹配 401 即时生效），
/// 并按 <see cref="SubsystemScopes"/> 目录做路由级 scope 拦截（接入未配置范围=全量放行），
/// 解析结果写入 HttpContext.Items 供控制器使用.
/// 必须注册在 <c>CustomAuthorizaMiddleware</c> 之前.
/// </summary>
public class SubsysAccessMiddleware : IMiddleware
{
    private const string SubsysPathPrefix = "/api/subsys";

    private const string TokenPath = "/api/subsys/token";
    private const string TokenRefreshPath = "/api/subsys/token/refresh";
    private const string PublicKeyPath = "/api/subsys/mesh/public-key";

    private const string InvalidTokenMessage =
        "Invalid or missing access credentials. Exchange an access token via POST /api/subsys/token with the appid and secret, then send 'Authorization: Bearer <token>'. Raw appid keys are no longer accepted.";

    private const string RawKeyRejectedMessage =
        "Raw appid keys are no longer accepted. Exchange an access token via POST /api/subsys/token with the appid and secret.";

    /// <summary>
    /// 路由前缀 → 所需 scope 映射（顺序匹配，最长优先由列表顺序保证）；
    /// 未命中路径不要求 scope（认证仍必须通过），新增协作面端点时应在此补充.
    /// </summary>
    private static readonly (string PathPrefix, string Scope)[] ScopeMap =
    [
        ("/api/subsys/ai/", SubsystemScopes.AiInvoke),
        ("/api/subsys/system/models", SubsystemScopes.ModelsRead),
        ("/api/subsys/system/users", SubsystemScopes.UsersRead),
        ("/api/subsys/system/teams", SubsystemScopes.TeamsRead),
        ("/api/subsys/system/org", SubsystemScopes.OrgRead),
        ("/api/subsys/system/messages", SubsystemScopes.MessagesSend),
        ("/api/subsys/system/notification", SubsystemScopes.NotificationsSend),
        ("/api/subsys/system/app-tokens", SubsystemScopes.AppTokensIssue),
        ("/api/subsys/sso/", SubsystemScopes.SsoDelegate),
        ("/api/subsys/events", SubsystemScopes.EventsSubscribe),
        ("/api/subsys/heartbeat", SubsystemScopes.SelfManage),
        ("/api/subsys/info", SubsystemScopes.SelfManage),
        ("/api/subsys/grants", SubsystemScopes.SelfManage),
    ];

    private readonly ISubsystemTokenProvider _subsystemTokenProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsysAccessMiddleware"/> class.
    /// </summary>
    /// <param name="subsystemTokenProvider">token 签发与校验服务.</param>
    public SubsysAccessMiddleware(ISubsystemTokenProvider subsystemTokenProvider)
    {
        _subsystemTokenProvider = subsystemTokenProvider;
    }

    /// <inheritdoc/>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var isSubsysPath = path.Equals(SubsysPathPrefix, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(SubsysPathPrefix + "/", StringComparison.OrdinalIgnoreCase);
        if (!isSubsysPath)
        {
            await next(context);
            return;
        }

        // token 换取/刷新、公钥分发为匿名端点直接放行
        if (path.Equals(TokenPath, StringComparison.OrdinalIgnoreCase)
            || path.Equals(TokenRefreshPath, StringComparison.OrdinalIgnoreCase)
            || path.Equals(PublicKeyPath, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var bearer = ReadBearerToken(context);
        if (string.IsNullOrEmpty(bearer))
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "authentication_error", "invalid_token", InvalidTokenMessage);
            return;
        }

        if (bearer.StartsWith(SubsystemAuthDefaults.KeyPrefixSystemApp, StringComparison.Ordinal))
        {
            // 裸 appid 直连已下线：token 化改造后凭据唯一入口为 /api/subsys/token
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "authentication_error", "raw_key_rejected", RawKeyRejectedMessage);
            return;
        }

        AccessAppEntity? app = null;
        if (bearer.Count(x => x == '.') == 2 && _subsystemTokenProvider.TryValidateAccessToken(bearer, out var appId, out var appKey))
        {
            // token 轨：按主体回库实时解析，状态以库内当前为准
            var databaseContext = context.RequestServices.GetRequiredService<DatabaseContext>();
            app = await databaseContext.AccessApps
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Level == AccessAppLevel.System && x.Id == appId, context.RequestAborted);
            if (app != null && !string.Equals(app.Key, appKey, StringComparison.Ordinal))
            {
                app = null;
            }
        }

        if (app == null)
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "authentication_error", "invalid_token", InvalidTokenMessage);
            return;
        }

        if (app.Status == AccessAppStatus.Disabled)
        {
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden, "permission_error", "subsys_app_disabled", "The access app is disabled.");
            return;
        }

        // 路由级 scope 拦截：接入未配置范围（空数组）= 全量放行（存量兼容）
        var requiredScope = ResolveRequiredScope(path);
        if (requiredScope != null)
        {
            var granted = SubsystemScopes.Parse(app.Scopes);
            if (!SubsystemScopes.HasScope(granted, requiredScope))
            {
                await WriteErrorAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "permission_error",
                    "insufficient_scope",
                    $"The access app is not granted the '{requiredScope}' scope.");
                return;
            }
        }

        context.Items[SubsystemAuthDefaults.CallerContextItemKey] = SubsysCallerContext.From(app);
        await next(context);
    }

    private static string? ResolveRequiredScope(string path)
    {
        foreach (var (pathPrefix, scope) in ScopeMap)
        {
            if (path.StartsWith(pathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return scope;
            }
        }

        return null;
    }

    private static string? ReadBearerToken(HttpContext context)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization) || !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization["Bearer ".Length..].Trim();
        return string.IsNullOrEmpty(token) ? null : token;
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string type, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { error = new { message, type, code } });
    }
}

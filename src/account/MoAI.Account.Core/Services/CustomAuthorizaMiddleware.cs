#pragma warning disable CA1031 // 不捕获常规异常类型

using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using MoAI.Account.Queries;
using MoAI.Account.Queries.Responses;
using MoAI.Infra;
using MoAI.Infra.Models;
using MoAI.Infra.Services;

namespace MoAI.Account.Services;

/// <summary>
/// 鉴权中间件.
/// </summary>
public class CustomAuthorizaMiddleware : IMiddleware
{
    private readonly IUserContextProvider _userContextProvider;
    private readonly ILogger<CustomAuthorizaMiddleware> _logger;
    private readonly IMediator _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomAuthorizaMiddleware"/> class.
    /// </summary>
    /// <param name="logger"></param>
    /// <param name="userContextProvider"></param>
    /// <param name="mediator"></param>
    public CustomAuthorizaMiddleware(ILogger<CustomAuthorizaMiddleware> logger, IUserContextProvider userContextProvider, IMediator mediator)
    {
        _logger = logger;
        _userContextProvider = userContextProvider;
        _mediator = mediator;
    }

    /// <inheritdoc/>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // 系统级接入事件 Hub 由机器端认证方案自行校验，不走站内用户态
        if (context.Request.Path.StartsWithSegments("/hub/subsys", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/hub/subsys-notifications", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var userContext = _userContextProvider.GetUserContext();

        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() != null)
        {
            await next(context);
            return;
        }

        // todo: 后续添加权限验证逻辑
        var authorizeData = endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>() ?? Array.Empty<IAuthorizeData>();

        if (authorizeData.Count > 0)
        {
            UserStateInfo? userState = null;
            try
            {
                userState = await _mediator.Send(new QueryUserStateCommand
                {
                    UserId = userContext.UserId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Can't query user state，user id: {UserId}", userContext.UserId);
            }

            // 禁用/删除的账号立即拦截；用户态查询失败时保持放行，维持原有容错语义.
            if (userState != null && (userState.IsDeleted || userState.IsDisable))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new BusinessValidationResult
                {
                    Code = StatusCodes.Status403Forbidden,
                    RequestId = context.TraceIdentifier,
                    Detail = "账号已被禁用",
                });
                return;
            }

            // 鉴权版本不一致 = 会话已被吊销（禁用/启用/强制下线/改密）：旧 access token 立即失效，
            // 前端 401 续期也会被 refresh_token 版本校验拒绝，最终回到登录页.
            if (userState != null
                && userContext.IsAuthenticated
                && userContext.UserId > 0
                && userContext.UserType == UserType.Normal
                && ReadAuthVersion(userContext) != userState.AuthVersion)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new BusinessValidationResult
                {
                    Code = StatusCodes.Status401Unauthorized,
                    RequestId = context.TraceIdentifier,
                    Detail = "登录状态已失效，请重新登录",
                });
                return;
            }

            // 强制两步验证：登录时未绑定 2FA 的用户（token 携带 mfa_pending）只放行绑定流程相关接口，
            // 绑定成功后用户态缓存已失效（TwoFactorEnabled=true），旧 token 立即恢复完整访问，无需重新登录.
            if (userState != null
                && !userState.TwoFactorEnabled
                && userContext.Properties.TryGetValue("mfa_pending", out var mfaPending)
                && string.Equals(mfaPending, "true", StringComparison.OrdinalIgnoreCase)
                && !IsMfaBindWhitelistedPath(context.Request.Path))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new BusinessValidationResult
                {
                    Code = StatusCodes.Status403Forbidden,
                    RequestId = context.TraceIdentifier,
                    Detail = "请先绑定两步验证后再使用系统",
                });
                return;
            }
        }

        await next(context);
    }

    /// <summary>
    /// 读取 token 中的鉴权版本：历史 token 无该声明时按 0 处理（升级前签发、且用户从未触发过版本递增时仍有效）.
    /// </summary>
    private static long ReadAuthVersion(UserContext userContext)
    {
        return userContext.Properties.TryGetValue(AppConst.AuthVersionClaim, out var value)
               && long.TryParse(value, out var version)
            ? version
            : 0;
    }

    /// <summary>
    /// 强制两步验证期间放行的接口前缀：两步验证绑定流程自身与当前用户信息查询.
    /// </summary>
    private static bool IsMfaBindWhitelistedPath(PathString path)
    {
        var value = path.Value ?? string.Empty;
        return value.StartsWith("/api/auth/two_factor", StringComparison.OrdinalIgnoreCase)
               || value.StartsWith("/api/account/userinfo", StringComparison.OrdinalIgnoreCase);
    }
}
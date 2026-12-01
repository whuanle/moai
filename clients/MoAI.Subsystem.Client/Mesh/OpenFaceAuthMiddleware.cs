using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MoAI.Subsystem.Client.Mesh;

/// <summary>
/// 开放面鉴权选项.
/// </summary>
public sealed class MeshOpenFaceOptions
{
    /// <summary>守护的路径前缀（子系统开放面统一协议前缀）.</summary>
    public string PathPrefix { get; set; } = "/api/open";

    /// <summary>开放面统一所需 scope（mesh token scopes 空配置=全量放行；目录见 MoAI SubsystemScopes）.</summary>
    public string RequiredScope { get; set; } = "capability:invoke";

    /// <summary>
    /// 额外的调用方 appid 白名单（非空时仅名单内的 appid 可调用，如 ["moai-platform", "moai-bi"]）；
    /// 空集合=不限制.
    /// </summary>
    public IReadOnlySet<string> AllowedCallerAppKeys { get; set; } = new HashSet<string>();
}

/// <summary>
/// 子系统开放面（/api/open/**）mesh token 鉴权中间件：
/// Bearer mesh token → 公钥验签（惰性拉取缓存）→ scope/appid 白名单拦截 →
/// 调用方上下文写入 HttpContext.Items（<see cref="MeshAuthDefaults.CallerContextItemKey"/>）.
/// 必须注册在 UseAuthentication/UseAuthorization 之前（开放面不依赖子系统自身用户体系）.
/// </summary>
public sealed class OpenFaceAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly MeshOpenFaceOptions _options;
    private readonly IMeshTokenValidator _validator;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenFaceAuthMiddleware"/> class.
    /// </summary>
    /// <param name="next">管道后续.</param>
    /// <param name="options">开放面选项.</param>
    /// <param name="validator">mesh token 验签器.</param>
    public OpenFaceAuthMiddleware(RequestDelegate next, MeshOpenFaceOptions options, IMeshTokenValidator validator)
    {
        _next = next;
        _options = options;
        _validator = validator;
    }

    /// <inheritdoc/>
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var guarded = path.Equals(_options.PathPrefix, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(_options.PathPrefix + "/", StringComparison.OrdinalIgnoreCase);
        if (!guarded)
        {
            await _next(context);
            return;
        }

        var token = ReadBearerToken(context);
        if (string.IsNullOrEmpty(token))
        {
            await WriteErrorAsync(context, 401, "invalid_token", "缺少 mesh token（Authorization: Bearer），凭据经 MoAI POST /api/subsys/token 换取.");
            return;
        }

        var result = await _validator.ValidateAsync(token, context.RequestAborted);
        if (!result.IsValid || result.Caller == null)
        {
            await WriteErrorAsync(context, 401, "invalid_token", result.Error ?? "token 无效.");
            return;
        }

        var caller = result.Caller;
        if (_options.AllowedCallerAppKeys.Count > 0 && !_options.AllowedCallerAppKeys.Contains(caller.AppKey))
        {
            await WriteErrorAsync(context, 403, "caller_not_allowed", "调用方不在开放面白名单内.");
            return;
        }

        if (caller.Scopes.Count > 0 && !caller.Scopes.Contains(_options.RequiredScope))
        {
            await WriteErrorAsync(context, 403, "insufficient_scope", $"调用方未授予 '{_options.RequiredScope}' 范围.");
            return;
        }

        context.Items[MeshAuthDefaults.CallerContextItemKey] = caller;
        await _next(context);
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

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { error = new { message, type = "authentication_error", code } });
    }
}

/// <summary>
/// 开放面中间件注册扩展.
/// </summary>
public static class MeshOpenFaceApplicationBuilderExtensions
{
    /// <summary>
    /// 启用开放面 mesh token 鉴权（守护 {prefix}/api/open/**）.
    /// </summary>
    /// <param name="app">应用构建器.</param>
    /// <param name="configureOptions">开放面选项（路径前缀/scope/调用方白名单），可空.</param>
    /// <param name="server">MoAI 服务地址（公钥拉取源）.</param>
    /// <returns>返回原构建器.</returns>
    public static IApplicationBuilder UseMeshOpenFace(this IApplicationBuilder app, string server, Action<MeshOpenFaceOptions>? configureOptions = null)
    {
        var options = new MeshOpenFaceOptions();
        configureOptions?.Invoke(options);
        return app.UseMiddleware<OpenFaceAuthMiddleware>(options);
    }
}

/// <summary>
/// mesh 验签器 DI 注册扩展.
/// </summary>
public static class MeshTokenValidatorServiceCollectionExtensions
{
    /// <summary>
    /// 注册 <see cref="IMeshTokenValidator"/>（单例，内含公钥内存缓存）.
    /// </summary>
    /// <param name="services">服务集合.</param>
    /// <param name="configure">验签选项.</param>
    /// <returns>返回服务集合.</returns>
    public static IServiceCollection AddMeshTokenValidator(this IServiceCollection services, Action<MeshTokenValidatorOptions> configure)
    {
        services.AddHttpClient("MoAI.MeshPublicKey");
        services.AddSingleton(sp =>
        {
            var options = new MeshTokenValidatorOptions();
            configure(options);
            return new MeshTokenValidator(options, sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<ILoggerFactory>().CreateLogger<MeshTokenValidator>());
        });
        return services;
    }
}

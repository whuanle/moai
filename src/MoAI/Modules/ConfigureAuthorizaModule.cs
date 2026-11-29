using Maomi;
using Microsoft.AspNetCore.Authentication;
using MoAI.Subsystem.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.Tokens;
using MoAI.Infra;
using MoAI.Infra.Services;
using System.Security.Claims;

namespace MoAI.Modules;

/// <summary>
/// 配置 授权 .
/// </summary>
public class ConfigureAuthorizaModule : IModule
{
    private readonly SystemOptions _systemOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureAuthorizaModule"/> class.
    /// </summary>
    /// <param name="systemOptions"></param>
    public ConfigureAuthorizaModule(SystemOptions systemOptions)
    {
        _systemOptions = systemOptions!;
    }

    /// <inheritdoc/>
    public void ConfigureServices(ServiceContext context)
    {
        using var serviceProvider = context.Services.BuildServiceProvider();
        var rsaProvider = serviceProvider.GetRequiredService<IRsaProvider>();

#if DEBUG
        Microsoft.IdentityModel.Logging.IdentityModelEventSource.ShowPII = true;
#endif

        context.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = "UserOrDelegation";
            options.DefaultChallengeScheme = "UserOrDelegation";
        })
            .AddPolicyScheme("UserOrDelegation", "User or subsystem delegation", options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/hub/subsys-notifications"))
                        return SubsystemAuthDefaults.UserScheme;
                    var header = context.Request.Headers.Authorization.ToString();
                    var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
                    // 未验证的类型仅用于选方案；目标方案仍严格验签、受众和类型。
                    var reader = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                    if (token.Length <= 16384 && reader.CanReadToken(token))
                    {
                        try
                        {
                            if (reader.ReadJwtToken(token).Header.Typ == SubsystemAuthDefaults.TokenTypeUserAccess)
                                return SubsystemAuthDefaults.UserScheme;
                        }
                        catch (ArgumentException) { }
                    }
                    return JwtBearerDefaults.AuthenticationScheme;
                };
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = rsaProvider.GetRsaSecurityKey(),
                    ValidateIssuer = true,
                    ValidIssuer = _systemOptions.Server,
                    ValidateAudience = true,
                    ValidAudience = _systemOptions.Server,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var requestPath = context.Request.Path;
                        if (requestPath.StartsWithSegments("/hub/subsys", StringComparison.OrdinalIgnoreCase)
                            || requestPath.StartsWithSegments("/hub/subsys-notifications", StringComparison.OrdinalIgnoreCase))
                        {
                            context.NoResult();
                            return Task.CompletedTask;
                        }

                        // SignalR WebSocket 握手无法携带 Authorization 头，浏览器经 access_token 查询参数传递（仅限 /hub 前缀）
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!StringValues.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hub"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = context =>
                    {
                        var logger = context.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ConfigureAuthorizaModule>>();
                        logger.LogWarning("JWT OnChallenge 触发：[Authorize] 被拒绝。Authorization头部存在={HasToken}，原因={Reason}",
                            context.Request.Headers.Authorization.Count > 0, context.AuthenticateFailure?.Message ?? context.Error);
                        return Task.CompletedTask;
                    },
                    OnAuthenticationFailed = context =>
                    {
                        // 不在此处直接改写响应状态码：最终 401 由 Authorization 的 Challenge 决定，
                        // 否则多认证方案场景（如 /api/teamres 的外部 token）会被内部方案误标 401
                        var logger = context.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ConfigureAuthorizaModule>>();
                        var path = context.Request.Path;
                        if (path.StartsWithSegments("/api/subsys", StringComparison.OrdinalIgnoreCase)
                            || path.StartsWithSegments("/hub/subsys", StringComparison.OrdinalIgnoreCase))
                        {
                            // 机器面由 SubsysAccessMiddleware / Hub 认证方案处理，默认内部 JWT 验签失败属预期
                            logger.LogDebug("机器面请求跳过内部 JWT: {Path}", path);
                        }
                        else
                        {
                            logger.LogError(context.Exception, "JWT 认证失败，token 无法通过验证: {Message} / [NoToken] = {NoToken}",
                                context.Exception?.Message, context.Request.Headers.Authorization.Count == 0 ? "true(未携带Authorization头)" : "false");
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        var logger = context.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ConfigureAuthorizaModule>>();
                        var principal = context.Principal;
                        logger.LogInformation("JWT TokenValidated 成功. IsAuthenticated={IsAuth}, Claims={Claims}, NameIdentifier={NameId}",
                            principal?.Identity?.IsAuthenticated,
                            string.Join(",", principal?.Claims.Select(c => $"{c.Type}={c.Value}") ?? Enumerable.Empty<string>()),
                            principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value);
                        return Task.CompletedTask;
                    },
                };
            });

        context.Services.AddAuthorization();
    }
}
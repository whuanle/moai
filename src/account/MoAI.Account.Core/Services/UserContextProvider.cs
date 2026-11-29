using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using MoAI.Infra;
using MoAI.Infra.Defaults;
using MoAI.Infra.Exceptions;
using MoAI.Infra.Extensions;
using MoAI.Infra.Helpers;
using MoAI.Infra.Models;
using MoAI.Infra.Services;
using System.Security.Claims;

namespace MoAI.Account.Services;

/// <summary>
/// 用户上下文提供者.
/// </summary>
public class UserContextProvider : IUserContextProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Microsoft.Extensions.Logging.ILogger<UserContextProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserContextProvider"/> class.
    /// </summary>
    /// <param name="httpContextAccessor"></param>
    /// <param name="logger"></param>
    public UserContextProvider(IHttpContextAccessor httpContextAccessor, Microsoft.Extensions.Logging.ILogger<UserContextProvider> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;

        _userContext = new Lazy<UserContext>(() =>
        {
            return Parse();
        });
    }

    private readonly Lazy<UserContext> _userContext;

    /// <inheritdoc/>
    public UserContext GetUserContext() => _userContext.Value;

    /// <inheritdoc/>
    public void SetUserContext(IUserIdContext userIdContext)
    {
        userIdContext.SetUserId(_userContext.Value.UserId);
        userIdContext.SetProperty(a => a.ContextUserType, _userContext.Value.UserType);
    }

    private DefaultUserContext Parse()
    {
        var httpContext = _httpContextAccessor.HttpContext;

        var user = httpContext?.User;
        if (httpContext == null || user == null || user.Identity == null || !user.Identity.IsAuthenticated)
        {
            return new DefaultUserContext
            {
                IsAuthenticated = false,
                UserId = 0,
                UserName = "Anonymous",
                NickName = "Anonymous",
                Email = string.Empty
            };
        }

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = user.FindFirstValue(ClaimTypes.Name);
        var nickName = user.FindFirstValue(JwtRegisteredClaimNames.Nickname);
        var email = user.FindFirstValue(ClaimTypes.Email);
        var userTypeRaw = user.FindFirstValue(JwtRegisteredClaimNames.Typ);

        // 自定义控制位 claim（mfa_pending/auth_version）回填 Properties，供授权中间件读取
        var properties = new Dictionary<string, string>();
        var mfaPending = user.FindFirstValue("mfa_pending");
        if (string.Equals(mfaPending, "true", StringComparison.OrdinalIgnoreCase))
        {
            properties["mfa_pending"] = "true";
        }

        var authVersion = user.FindFirstValue(AppConst.AuthVersionClaim);
        if (!string.IsNullOrEmpty(authVersion))
        {
            properties[AppConst.AuthVersionClaim] = authVersion;
        }

        return new DefaultUserContext
        {
            IsAuthenticated = user.Identity.IsAuthenticated,
            UserId = long.TryParse(userId, out var guid) ? guid : throw new BusinessException("Token 格式错误") { StatusCode = 401 },
            UserName = userName ?? string.Empty,
            NickName = nickName ?? string.Empty,
            Email = email ?? string.Empty,
            UserType = string.IsNullOrWhiteSpace(userTypeRaw) ? UserType.None : userTypeRaw.JsonToObject<UserType>(),
            Properties = properties
        };
    }
}

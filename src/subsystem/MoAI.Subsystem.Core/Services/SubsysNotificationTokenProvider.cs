using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Maomi;
using Microsoft.IdentityModel.Tokens;
using MoAI.Infra;
using MoAI.Infra.Services;

namespace MoAI.Subsystem.Services;

/// <summary>仅限浏览器个人通知的短期凭据，与机器及站内 token 隔离.</summary>
[InjectOnScoped]
public class SubsysNotificationTokenProvider(IRsaProvider rsa, SystemOptions options)
{
    public const string Scheme = "SubsystemNotification";
    public const string TokenType = "subsystem_notification";
    public const string AppClaim = "notification_app";

    public (string Token, DateTimeOffset ExpiresAt) Issue(Guid appId, long userId, long version)
    {
        var expires = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds());
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Server,
            Audience = options.Server + "|notification",
            Subject = new ClaimsIdentity([
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(AppClaim, appId.ToString("N")),
                new Claim(AppConst.AuthVersionClaim, version.ToString()),
                new Claim("token_type", TokenType),
            ]),
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa.GetPrivateRsa()), SecurityAlgorithms.RsaSha256),
            TokenType = TokenType,
        });
        return (handler.WriteToken(token), expires);
    }

    public ClaimsPrincipal? Validate(string token, out DateTimeOffset expiresAt)
    {
        expiresAt = default;
        try
        {
            var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(token, new TokenValidationParameters
            {
                ValidIssuer = options.Server,
                ValidAudience = options.Server + "|notification",
                IssuerSigningKey = rsa.GetRsaSecurityKey(),
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ClockSkew = TimeSpan.Zero,
                ValidTypes = [TokenType],
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            }, out var validated);
            if (principal.FindFirst("token_type")?.Value != TokenType) return null;
            expiresAt = new DateTimeOffset(validated.ValidTo, TimeSpan.Zero);
            return principal;
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException) { return null; }
    }
}

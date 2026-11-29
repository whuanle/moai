using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MoAI.Database;
using MoAI.Infra;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Hubs;

/// <summary>用户委托认证；机器与 refresh 不能进入普通用户 API.</summary>
public class SubsystemUserAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISubsystemTokenProvider tokens,
    SubsysUserNotificationAccess access,
    SubsystemUserSessions sessions,
    DatabaseContext database) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Path.StartsWithSegments("/api/subsys")
            || Request.Path.StartsWithSegments("/hub/subsys"))
            return AuthenticateResult.NoResult();

        if (!Request.Path.StartsWithSegments("/api") && !Request.Path.StartsWithSegments("/hub/subsys-notifications"))
            return AuthenticateResult.NoResult();

        var header = Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : string.Empty;
        if (string.IsNullOrEmpty(token) && Request.Path.StartsWithSegments("/hub/subsys-notifications"))
            token = Request.Query["access_token"].ToString();
        if (string.IsNullOrEmpty(token)) return AuthenticateResult.NoResult();
        var principal = tokens.ValidateUserToken(token);
        if (principal == null) return AuthenticateResult.Fail("Invalid user delegation.");
        var appId = Guid.Parse(principal.FindFirst(SubsystemAuthDefaults.ClaimSubsystemId)!.Value);
        var sid = Guid.ParseExact(principal.FindFirst(SubsystemAuthDefaults.ClaimSessionId)!.Value, "N");
        var userId = long.Parse(principal.FindFirst("sub")!.Value);
        var version = long.Parse(principal.FindFirst(AppConst.AuthVersionClaim)!.Value);
        if (!await sessions.IsActiveAsync(appId, sid)
            || !await access.IsValidAsync(appId, userId, version, Context.RequestAborted))
            return AuthenticateResult.Fail("User delegation revoked.");

        var origin = Request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin))
        {
            var callbacks = await database.AccessApps.Where(x => x.Id == appId).Select(x => x.CallbackUrls).SingleAsync(Context.RequestAborted);
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var incoming)
                || incoming.Scheme is not ("http" or "https")
                || !SubsystemCallbacks.Parse(callbacks).Any(x => Uri.TryCreate(x, UriKind.Absolute, out var callback)
                    && string.Equals(callback.GetLeftPart(UriPartial.Authority), incoming.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)))
                return AuthenticateResult.Fail("Delegation origin denied.");
        }

        var user = await database.Users.AsNoTracking().SingleAsync(x => x.Id == userId, Context.RequestAborted);
        var identity = new ClaimsIdentity(principal.Claims, Scheme.Name);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ClaimTypes.Name, user.UserName));
        identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
        identity.AddClaim(new Claim("nickname", user.NickName));
        identity.AddClaim(new Claim("typ", "normal"));
        var expires = DateTimeOffset.FromUnixTimeSeconds(long.Parse(principal.FindFirst("exp")!.Value));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = expires }, Scheme.Name));
    }
}

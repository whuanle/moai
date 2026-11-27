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

/// <summary>浏览器通知专用认证；不接受机器、站内或 BI token.</summary>
public class SubsysNotificationAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SubsysNotificationTokenProvider tokens,
    SubsysUserNotificationAccess access,
    DatabaseContext database) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : Request.Query["access_token"].ToString();
        if (string.IsNullOrWhiteSpace(token)) return AuthenticateResult.Fail("Notification credential required.");
        var principal = tokens.Validate(token, out var expires);
        if (principal == null
            || !Guid.TryParse(principal.FindFirst(SubsysNotificationTokenProvider.AppClaim)?.Value, out var appId)
            || !long.TryParse(principal.FindFirst("sub")?.Value, out var userId)
            || !long.TryParse(principal.FindFirst(AppConst.AuthVersionClaim)?.Value, out var version)
            || !await access.IsValidAsync(appId, userId, version, Context.RequestAborted))
            return AuthenticateResult.Fail("Notification credential invalid.");

        // WebSocket 不受 CORS 预检保护，Origin 需与注册的子系统回调来源匹配。
        var origin = Request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin))
        {
            var callbacks = await database.AccessApps.Where(x => x.Id == appId).Select(x => x.CallbackUrls).SingleAsync(Context.RequestAborted);
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var incoming)
                || !SubsystemCallbacks.Parse(callbacks).Any(x => Uri.TryCreate(x, UriKind.Absolute, out var callback)
                    && string.Equals(callback.GetLeftPart(UriPartial.Authority), incoming.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)))
                return AuthenticateResult.Fail("Notification origin denied.");
        }

        var identity = new ClaimsIdentity(principal.Claims, Scheme.Name, "sub", ClaimTypes.Role);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = expires }, Scheme.Name));
    }
}

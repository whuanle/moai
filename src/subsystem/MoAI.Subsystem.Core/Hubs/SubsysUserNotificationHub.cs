using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Infra;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Hubs;

/// <summary>浏览器直连个人通知，只订阅凭据绑定的本人，无指定他人方法.</summary>
[Authorize(AuthenticationSchemes = SubsysNotificationTokenProvider.Scheme)]
[HttpLogging(HttpLoggingFields.None)]
public class SubsysUserNotificationHub(
    SubsysUserNotificationAccess access,
    SubsysNotificationSubscriptions subscriptions,
    DatabaseContext database) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var appId = Guid.Parse(Context.User!.FindFirst(SubsysNotificationTokenProvider.AppClaim)!.Value);
        var userId = long.Parse(Context.User.FindFirst("sub")!.Value);
        var version = long.Parse(Context.User.FindFirst(AppConst.AuthVersionClaim)!.Value);
        var expires = DateTimeOffset.FromUnixTimeSeconds(long.Parse(Context.User.FindFirst("exp")!.Value));
        if (expires <= DateTimeOffset.UtcNow || !await access.IsValidAsync(appId, userId, version, Context.ConnectionAborted))
        {
            Context.Abort();
            return;
        }
        await subscriptions.AddAsync(appId, Context.ConnectionId, userId, version, expires);
        // 先订阅再回查，断线窗口只恢复合并未读提醒。
        if (await database.Messages.AnyAsync(x => x.RecipientUserId == userId && !x.IsRead, Context.ConnectionAborted))
            await Clients.Caller.SendAsync("onNotification", new { @event = "message.unread" }, Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var appId = Guid.Parse(Context.User!.FindFirst(SubsysNotificationTokenProvider.AppClaim)!.Value);
        var userId = long.Parse(Context.User.FindFirst("sub")!.Value);
        var version = long.Parse(Context.User.FindFirst(AppConst.AuthVersionClaim)!.Value);
        await subscriptions.RemoveAsync(appId, Context.ConnectionId, userId, version);
        await base.OnDisconnectedAsync(exception);
    }
}

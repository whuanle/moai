using Maomi;
using Microsoft.AspNetCore.SignalR;
using MoAI.Message.Models;
using MoAI.Message.Services;
using MoAI.Subsystem.Hubs;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 浏览器个人通知旁路；逐接入批量复核准入及原始会话版本，只推变化信号.
/// </summary>
[InjectOnScoped]
public class SubsysUserEventSink(
    SubsysNotificationSubscriptions subscriptions,
    SubsysUserNotificationAccess access,
    SubsystemUserSessions sessions,
    IHubContext<SubsysUserNotificationHub> hub) : IUserEventSink
{
    /// <inheritdoc/>
    public async Task PushAsync(IReadOnlyCollection<long> userIds, EventPushItem item, CancellationToken cancellationToken)
    {
        if (item.Event != EventNames.MessageNew) return;
        var targets = await subscriptions.ReadAsync(userIds);
        foreach (var app in targets.GroupBy(x => x.AppId))
        {
            var ids = app.Select(x => x.UserId).Distinct().ToArray();
            var allowed = await access.AllowedAsync(app.Key, ids, cancellationToken);
            var versions = await access.VersionsAsync(ids, cancellationToken);
            foreach (var target in app.Where(x => allowed.Contains(x.UserId)
                && versions.TryGetValue(x.UserId, out var version) && version == x.Version))
            {
                if (!await sessions.IsActiveAsync(app.Key, target.SessionId)) continue;
                await hub.Clients.Client(target.ConnectionId).SendAsync("onNotification", new
                {
                    userId = target.UserId.ToString(),
                    @event = EventNames.MessageNew,
                    time = item.Time,
                }, cancellationToken);
            }
        }
    }
}

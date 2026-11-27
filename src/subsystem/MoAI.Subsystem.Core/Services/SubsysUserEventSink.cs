using Maomi;
using Microsoft.AspNetCore.SignalR;
using MoAI.Message.Models;
using MoAI.Message.Services;
using MoAI.Subsystem.Hubs;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 个人消息的机器订阅旁路；逐接入批量复核，事件仅含用户标识与变化信号.
/// </summary>
[InjectOnScoped]
public class SubsysUserEventSink(
    SubsysNotificationSubscriptions subscriptions,
    SubsysUserNotificationAccess access,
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

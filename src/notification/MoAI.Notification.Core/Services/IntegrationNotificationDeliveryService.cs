using System.Text.Json;
using Maomi;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Notification.Models;

namespace MoAI.Notification.Services;

/// <summary>数据库认领与有限重试；接收方对供应商超时的至少一次语义负责.</summary>
[InjectOnScoped]
public class IntegrationNotificationDeliveryService(DatabaseContext db, IntegrationNotificationService access, NotificationChannelDispatcher dispatcher)
{
    public async Task<bool> ProcessOneAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var item = await db.NotificationIntegrationDeliveries.AsNoTracking()
            .Where(x => (x.State == "pending" || x.State == "retrying" || x.State == "sending")
                && x.NextAttempt <= now && (x.LeaseUntil == null || x.LeaseUntil < now))
            .OrderBy(x => x.NextAttempt).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (item == null) return false;
        var token = Guid.CreateVersion7();
        var claimed = await db.NotificationIntegrationDeliveries.Where(x => x.Id == item.Id && x.Attempts == item.Attempts
            && x.State == item.State && (x.LeaseUntil == null || x.LeaseUntil < now))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.LeaseToken, token)
                .SetProperty(x => x.LeaseUntil, now.AddMinutes(10)).SetProperty(x => x.State, "sending")
                .SetProperty(x => x.Attempts, item.Attempts + 1), ct);
        if (claimed == 0) return true;
        var state = "failed";
        var result = "通知投递失败";
        long logId = 0;
        try
        {
            var request = await db.NotificationIntegrationRequests.AsNoTracking().SingleAsync(x => x.Id == item.RequestId, ct);
            await access.EnsureIntegrationAsync(request.IntegrationId, ct);
            var authorized = await db.NotificationIntegrationGrants.AnyAsync(x => x.IntegrationId == request.IntegrationId && x.ChannelId == item.ChannelId, ct);
            var channel = await db.NotificationChannels.AsNoTracking().FirstOrDefaultAsync(x => x.Id == item.ChannelId && x.Enabled && x.Type != 7, ct);
            if (!authorized || channel == null)
            {
                result = "通知渠道已撤权、停用或删除";
            }
            else if (item.Attempts >= 4)
            {
                result = "通知投递重试次数已耗尽";
            }
            else
            {
                var message = JsonSerializer.Deserialize<NotificationMessage>(request.Payload, IntegrationNotificationService.JsonOptions)
                    ?? throw new InvalidOperationException("Missing notification payload");
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(90));
                var sent = await dispatcher.SendAsync(channel, message, timeout.Token);
                state = sent.Success ? "success" : item.Attempts + 1 >= 4 ? "failed" : "retrying";
                result = sent.Success ? string.Empty : "通知渠道投递失败，请在 MoAI 通知中心检查渠道状态";
                var log = new NotificationLogEntity
                {
                    ChannelId = channel.Id, ChannelName = channel.Name, ChannelType = channel.Type,
                    Level = (int)message.Level, Title = message.Title, Content = message.Content,
                    TargetUserIds = string.Join(',', message.TargetUserIds ?? []),
                    Recipients = string.Join(',', channel.Type == 6 ? message.EmailRecipients ?? [] : message.PhoneNumbers ?? []),
                    Status = sent.Success ? (int)NotificationSendStatus.Success : (int)NotificationSendStatus.Failed,
                    Error = result, DurationMs = sent.DurationMs,
                };
                if (log.TargetUserIds.Length > 1000) log.TargetUserIds = log.TargetUserIds[..1000];
                if (log.Recipients.Length > 1000) log.Recipients = log.Recipients[..1000];
                db.NotificationLogs.Add(log);
                await db.SaveChangesAsync(ct);
                logId = log.Id;
            }
        }
        catch (MoAI.Infra.Exceptions.BusinessException)
        {
            result = "系统级接入或通知渠道不可用";
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            state = item.Attempts + 1 >= 4 ? "failed" : "retrying";
        }
        if (ct.IsCancellationRequested) return true; // lease expires and is reclaimed after restart
        await db.NotificationIntegrationDeliveries.Where(x => x.Id == item.Id && x.LeaseToken == token)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.State, state).SetProperty(x => x.Result, result)
                .SetProperty(x => x.NextAttempt, DateTimeOffset.UtcNow.AddSeconds(Math.Min(300, 15 * Math.Pow(2, item.Attempts))))
                .SetProperty(x => x.LeaseUntil, (DateTimeOffset?)null).SetProperty(x => x.NotificationLogId, logId), ct);
        return true;
    }
}

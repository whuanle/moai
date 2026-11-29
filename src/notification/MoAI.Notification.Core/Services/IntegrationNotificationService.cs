using System.Security.Cryptography;
using System.Text.Json;
using Maomi;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Infra.Exceptions;
using MoAI.Notification.Commands;
using MoAI.Notification.Models;

namespace MoAI.Notification.Services;

/// <summary>机器通知受理：授权、参数及幂等校验先于任何外发.</summary>
[InjectOnScoped]
public class IntegrationNotificationService(DatabaseContext db, NotificationTemplateApplier templates)
{
    internal static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task EnsureIntegrationAsync(Guid id, CancellationToken ct)
    {
        if (!await db.AccessApps.AnyAsync(x => x.Id == id && x.Level == AccessAppLevel.System && x.Status == AccessAppStatus.Enabled, ct))
            throw new BusinessException("系统级接入不可用") { StatusCode = 403 };
    }

    public async Task<List<IntegrationNotificationChannel>> ChannelsAsync(Guid id, bool management, CancellationToken ct)
    {
        await EnsureIntegrationAsync(id, ct);
        var granted = db.NotificationIntegrationGrants.Where(x => x.IntegrationId == id).Select(x => x.ChannelId);
        var channels = db.NotificationChannels.AsNoTracking().Where(x => x.Type != (int)NotificationChannelType.InSite);
        if (!management) channels = channels.Where(x => x.Enabled && granted.Contains(x.Id));
        return await channels.OrderBy(x => x.Id).Select(x => new IntegrationNotificationChannel
        {
            Id = x.Id, Name = x.Name, Type = (NotificationChannelType)x.Type, Description = x.Description,
            Enabled = x.Enabled, Authorized = granted.Contains(x.Id),
            RequiresUsers = x.Type >= 16 && x.Type <= 18,
            RequiresEmail = x.Type == 6, RequiresPhone = x.Type == 19 || x.Type == 20,
            RequiresTemplate = x.Type == 19 || x.Type == 20,
        }).ToListAsync(ct);
    }

    public async Task<bool> GrantAsync(Guid id, List<long> channelIds, CancellationToken ct)
    {
        // Management may configure a temporarily disabled integration, but never a team credential.
        if (!await db.AccessApps.AnyAsync(x => x.Id == id && x.Level == AccessAppLevel.System, ct))
            throw new BusinessException("系统级接入不存在") { StatusCode = 404 };
        if (await db.NotificationChannels.CountAsync(x => channelIds.Contains(x.Id) && x.Type != 7, ct) != channelIds.Count)
            throw new BusinessException("通知渠道不存在或不可授权") { StatusCode = 400 };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 19))", ct);
        var old = await db.NotificationIntegrationGrants.Where(x => x.IntegrationId == id).ToListAsync(ct);
        db.NotificationIntegrationGrants.RemoveRange(old.Where(x => !channelIds.Contains(x.ChannelId)));
        foreach (var channelId in channelIds.Except(old.Select(x => x.ChannelId)))
            db.NotificationIntegrationGrants.Add(new() { Id = Guid.CreateVersion7(), IntegrationId = id, ChannelId = channelId });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<IntegrationNotificationReceipt> ReceiptAsync(Guid integrationId, Guid id, bool replayed, CancellationToken ct)
    {
        if (!await db.NotificationIntegrationRequests.AnyAsync(x => x.Id == id && x.IntegrationId == integrationId, ct))
            throw new BusinessException("通知回执不存在") { StatusCode = 404 };
        var deliveries = await db.NotificationIntegrationDeliveries.AsNoTracking().Where(x => x.RequestId == id)
            .OrderBy(x => x.ChannelId).Select(x => new IntegrationNotificationDelivery
            { ChannelId = x.ChannelId, State = x.State, Attempts = x.Attempts, Result = x.Result }).ToListAsync(ct);
        return new() { Id = id, Replayed = replayed, Deliveries = deliveries };
    }

    public async Task<IntegrationNotificationReceipt> SubmitAsync(SubmitIntegrationNotificationCommand command, CancellationToken ct)
    {
        await EnsureIntegrationAsync(command.IntegrationId, ct);
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Channels = command.ChannelIds.Order().ToArray(), command.Title, command.Content, command.Level,
            Users = command.TargetUserIds.Distinct().Order().ToArray(),
            Emails = command.EmailRecipients.Distinct().Order(StringComparer.Ordinal).ToArray(),
            Phones = command.PhoneNumbers.Distinct().Order(StringComparer.Ordinal).ToArray(),
            command.TemplateId, Variables = command.TemplateVariables.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray(),
        });
        var hash = Convert.ToHexString(SHA256.HashData(canonical));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({command.IntegrationId.ToString()}, 19))", ct);
        var prior = await db.NotificationIntegrationRequests.AsNoTracking().FirstOrDefaultAsync(
            x => x.IntegrationId == command.IntegrationId && x.IdempotencyKey == command.IdempotencyKey, ct);
        if (prior != null)
        {
            if (prior.RequestHash != hash) throw new BusinessException("幂等键已用于不同通知") { StatusCode = 409 };
            await tx.CommitAsync(ct);
            return await ReceiptAsync(command.IntegrationId, prior.Id, true, ct);
        }
        var since = DateTimeOffset.UtcNow.AddMinutes(-1);
        if (await db.NotificationIntegrationRequests.CountAsync(x => x.IntegrationId == command.IntegrationId && x.CreateTime >= since, ct) >= 30)
            throw new BusinessException("通知提交过于频繁") { StatusCode = 429 };
        var available = await ChannelsAsync(command.IntegrationId, false, ct);
        var selected = available.Where(x => command.ChannelIds.Contains(x.Id)).ToList();
        if (selected.Count != command.ChannelIds.Count)
            throw new BusinessException("所选通知渠道未授权、已停用或不存在") { StatusCode = 403 };
        if (selected.Any(x => x.RequiresUsers) && command.TargetUserIds.Count == 0
            || selected.Any(x => x.RequiresEmail) && command.EmailRecipients.Count == 0
            || selected.Any(x => x.RequiresPhone) && command.PhoneNumbers.Count == 0)
            throw new BusinessException("所选通知渠道缺少收件人") { StatusCode = 400 };
        var users = command.TargetUserIds.Distinct().ToArray();
        if (users.Length > 0 && await db.Users.CountAsync(x => users.Contains(x.Id) && !x.IsDisable, ct) != users.Length)
            throw new BusinessException("通知收件用户不存在或已禁用") { StatusCode = 400 };
        var message = await templates.ApplyAsync(new NotificationMessage
        {
            Title = command.Title, Content = command.Content, Level = command.Level,
            Source = "subsystem:" + command.IntegrationId, TargetUserIds = users,
            EmailRecipients = command.EmailRecipients.Distinct().ToArray(),
            PhoneNumbers = command.PhoneNumbers.Distinct().ToArray(),
            TemplateId = command.TemplateId, TemplateVariables = command.TemplateVariables,
        }, ct);
        if (message.Title.Length > 200 || message.Content.Length > 4000)
            throw new BusinessException("通知模板渲染结果过长") { StatusCode = 400 };
        if (selected.Any(x => x.Type == NotificationChannelType.AliyunSms) && string.IsNullOrWhiteSpace(message.SmsAliyunTemplateCode)
            || selected.Any(x => x.Type == NotificationChannelType.TencentSms) && string.IsNullOrWhiteSpace(message.SmsTencentTemplateId))
            throw new BusinessException("短信通知缺少平台模板映射") { StatusCode = 400 };
        var request = new NotificationIntegrationRequestEntity
        {
            Id = Guid.CreateVersion7(), IntegrationId = command.IntegrationId, IdempotencyKey = command.IdempotencyKey,
            RequestHash = hash, Payload = JsonSerializer.Serialize(message, JsonOptions),
        };
        db.NotificationIntegrationRequests.Add(request);
        foreach (var channel in selected)
            db.NotificationIntegrationDeliveries.Add(new()
            {
                Id = Guid.CreateVersion7(), RequestId = request.Id, ChannelId = channel.Id,
                State = "pending", Result = string.Empty, LeaseToken = Guid.Empty, NextAttempt = DateTimeOffset.UtcNow,
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ReceiptAsync(command.IntegrationId, request.Id, false, ct);
    }
}

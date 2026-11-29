using System;
using System.Collections.Generic;
using MoAI.Database.Audits;

#pragma warning disable CA1051
#pragma warning disable SA1401
#pragma warning disable SA1600
#pragma warning disable SA1601
#pragma warning disable SA1204
namespace MoAI.Database.Entities;

/// <summary>
/// 子系统通知可靠投递，租约及有限重试.
/// </summary>
public partial class NotificationIntegrationDeliveryEntity : IFullAudited
{
    public Guid Id { get; set; }

    public Guid RequestId { get; set; }

    public long ChannelId { get; set; }

    public string State { get; set; } = default!;

    public int Attempts { get; set; }

    public DateTimeOffset NextAttempt { get; set; }

    public DateTimeOffset? LeaseUntil { get; set; }

    public Guid LeaseToken { get; set; }

    public string Result { get; set; } = default!;

    public long NotificationLogId { get; set; }

    public long CreateUserId { get; set; }

    public DateTimeOffset CreateTime { get; set; }

    public long UpdateUserId { get; set; }

    public DateTimeOffset UpdateTime { get; set; }

    public long IsDeleted { get; set; }
}

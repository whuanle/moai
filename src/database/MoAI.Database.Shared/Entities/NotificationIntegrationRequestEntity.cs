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
/// 子系统通知幂等提交回执，保留键防止重复提交.
/// </summary>
public partial class NotificationIntegrationRequestEntity : IFullAudited
{
    public Guid Id { get; set; }

    public Guid IntegrationId { get; set; }

    public string IdempotencyKey { get; set; } = default!;

    public string RequestHash { get; set; } = default!;

    public string Payload { get; set; } = default!;

    public long CreateUserId { get; set; }

    public DateTimeOffset CreateTime { get; set; }

    public long UpdateUserId { get; set; }

    public DateTimeOffset UpdateTime { get; set; }

    public long IsDeleted { get; set; }
}

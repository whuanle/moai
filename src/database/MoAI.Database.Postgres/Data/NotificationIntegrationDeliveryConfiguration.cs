using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoAI.Database.Entities;

#pragma warning disable CA1051
#pragma warning disable SA1401
#pragma warning disable SA1600
#pragma warning disable SA1601
#pragma warning disable SA1204
namespace MoAI.Database;

/// <summary>
/// 子系统通知可靠投递，租约及有限重试.
/// </summary>
internal partial class NotificationIntegrationDeliveryConfiguration : IEntityTypeConfiguration<NotificationIntegrationDeliveryEntity>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<NotificationIntegrationDeliveryEntity> builder)
    {
        var entity = builder;
        entity.HasKey(e => e.Id).HasName("notification_integration_delivery_pkey");

        entity.ToTable("notification_integration_delivery", tb => tb.HasComment("子系统通知可靠投递，租约及有限重试"));

        entity.HasIndex(e => new { e.RequestId, e.ChannelId }, "notification_integration_delivery_item_uq").IsUnique();

        entity.HasIndex(e => new { e.State, e.NextAttempt }, "notification_integration_delivery_pending_idx");

        entity.Property(e => e.Id)
            .ValueGeneratedNever()
            .HasColumnName("id");
        entity.Property(e => e.Attempts).HasColumnName("attempts");
        entity.Property(e => e.ChannelId).HasColumnName("channel_id");
        entity.Property(e => e.CreateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("create_time");
        entity.Property(e => e.CreateUserId).HasColumnName("create_user_id");
        entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
        entity.Property(e => e.LeaseToken).HasColumnName("lease_token");
        entity.Property(e => e.LeaseUntil).HasColumnName("lease_until");
        entity.Property(e => e.NextAttempt)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("next_attempt");
        entity.Property(e => e.NotificationLogId).HasColumnName("notification_log_id");
        entity.Property(e => e.RequestId).HasColumnName("request_id");
        entity.Property(e => e.Result)
            .HasMaxLength(512)
            .HasDefaultValueSql("''::character varying")
            .HasColumnName("result");
        entity.Property(e => e.State)
            .HasMaxLength(24)
            .HasDefaultValueSql("'pending'::character varying")
            .HasColumnName("state");
        entity.Property(e => e.UpdateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("update_time");
        entity.Property(e => e.UpdateUserId).HasColumnName("update_user_id");

        OnConfigurePartial(entity);
    }

    partial void OnConfigurePartial(EntityTypeBuilder<NotificationIntegrationDeliveryEntity> modelBuilder);
}

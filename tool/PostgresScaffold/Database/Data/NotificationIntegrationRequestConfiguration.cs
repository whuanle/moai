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
/// 子系统通知幂等提交回执，保留键防止重复提交.
/// </summary>
internal partial class NotificationIntegrationRequestConfiguration : IEntityTypeConfiguration<NotificationIntegrationRequestEntity>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<NotificationIntegrationRequestEntity> builder)
    {
        var entity = builder;
        entity.HasKey(e => e.Id).HasName("notification_integration_request_pkey");

        entity.ToTable("notification_integration_request", tb => tb.HasComment("子系统通知幂等提交回执，保留键防止重复提交"));

        entity.HasIndex(e => new { e.IntegrationId, e.IdempotencyKey }, "notification_integration_request_key_uq").IsUnique();

        entity.Property(e => e.Id)
            .ValueGeneratedNever()
            .HasColumnName("id");
        entity.Property(e => e.CreateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("create_time");
        entity.Property(e => e.CreateUserId).HasColumnName("create_user_id");
        entity.Property(e => e.IdempotencyKey)
            .HasMaxLength(160)
            .HasColumnName("idempotency_key");
        entity.Property(e => e.IntegrationId).HasColumnName("integration_id");
        entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
        entity.Property(e => e.Payload)
            .HasColumnType("jsonb")
            .HasColumnName("payload");
        entity.Property(e => e.RequestHash)
            .HasMaxLength(64)
            .HasColumnName("request_hash");
        entity.Property(e => e.UpdateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("update_time");
        entity.Property(e => e.UpdateUserId).HasColumnName("update_user_id");

        OnConfigurePartial(entity);
    }

    partial void OnConfigurePartial(EntityTypeBuilder<NotificationIntegrationRequestEntity> modelBuilder);
}

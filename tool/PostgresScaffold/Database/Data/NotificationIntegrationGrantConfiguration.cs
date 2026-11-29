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
/// 系统级接入通知渠道显式授权.
/// </summary>
internal partial class NotificationIntegrationGrantConfiguration : IEntityTypeConfiguration<NotificationIntegrationGrantEntity>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<NotificationIntegrationGrantEntity> builder)
    {
        var entity = builder;
        entity.HasKey(e => e.Id).HasName("notification_integration_grant_pkey");

        entity.ToTable("notification_integration_grant", tb => tb.HasComment("系统级接入通知渠道显式授权"));

        entity.HasIndex(e => new { e.IntegrationId, e.ChannelId, e.IsDeleted }, "notification_integration_grant_active_uq").IsUnique();

        entity.Property(e => e.Id)
            .ValueGeneratedNever()
            .HasColumnName("id");
        entity.Property(e => e.ChannelId).HasColumnName("channel_id");
        entity.Property(e => e.CreateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("create_time");
        entity.Property(e => e.CreateUserId).HasColumnName("create_user_id");
        entity.Property(e => e.IntegrationId).HasColumnName("integration_id");
        entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
        entity.Property(e => e.UpdateTime)
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .HasColumnName("update_time");
        entity.Property(e => e.UpdateUserId).HasColumnName("update_user_id");

        OnConfigurePartial(entity);
    }

    partial void OnConfigurePartial(EntityTypeBuilder<NotificationIntegrationGrantEntity> modelBuilder);
}

using Microsoft.EntityFrameworkCore;
using MoAI.Database.Entities;

namespace MoAI.Database;

/// <summary>子系统通知增量实体入口，配置由 DB-first 生成.</summary>
public partial class DatabaseContext
{
    public virtual DbSet<NotificationIntegrationGrantEntity> NotificationIntegrationGrants { get; set; }
    public virtual DbSet<NotificationIntegrationRequestEntity> NotificationIntegrationRequests { get; set; }
    public virtual DbSet<NotificationIntegrationDeliveryEntity> NotificationIntegrationDeliveries { get; set; }
}

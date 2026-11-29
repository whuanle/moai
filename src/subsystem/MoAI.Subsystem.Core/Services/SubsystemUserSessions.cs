using Maomi;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.Subsystem.Services;

/// <summary>跨实例撤销用户委托会话；保留时间覆盖全部已签发 refresh 的寿命.</summary>
[InjectOnScoped]
public class SubsystemUserSessions(IRedisDatabase redis)
{
    private static string Key(Guid appId, Guid sessionId) => $"subsys:user:revoked:{appId:N}:{sessionId:N}";

    public async Task<bool> IsActiveAsync(Guid appId, Guid sessionId)
        => sessionId != Guid.Empty && !await redis.Database.KeyExistsAsync(Key(appId, sessionId));

    public Task RevokeAsync(Guid appId, Guid sessionId)
        => redis.Database.StringSetAsync(Key(appId, sessionId), "1", TimeSpan.FromDays(8));
}

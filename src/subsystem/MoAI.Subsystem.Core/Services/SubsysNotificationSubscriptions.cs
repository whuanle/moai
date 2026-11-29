using Maomi;
using StackExchange.Redis;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.Subsystem.Services;

/// <summary>浏览器个人订阅；租约不超过 token 到期时间，Redis 跨实例路由.</summary>
[InjectOnScoped]
public class SubsysNotificationSubscriptions(IRedisDatabase redis)
{
    private static string Key(long userId) => $"subsys:notify:browser:{userId}";
    private static string Member(Guid appId, string connectionId, long version, Guid sessionId) => $"{appId:N}:{connectionId}:{version}:{sessionId:N}";

    public async Task AddAsync(Guid appId, string connectionId, long userId, long version, DateTimeOffset expires, Guid sessionId)
    {
        await redis.Database.SortedSetAddAsync(Key(userId), Member(appId, connectionId, version, sessionId), expires.ToUnixTimeSeconds());
        await redis.Database.KeyExpireAsync(Key(userId), expires - DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1));
    }

    public Task RemoveAsync(Guid appId, string connectionId, long userId, long version, Guid sessionId)
        => redis.Database.SortedSetRemoveAsync(Key(userId), Member(appId, connectionId, version, sessionId));

    public async Task<IReadOnlyList<(Guid AppId, string ConnectionId, long UserId, long Version, Guid SessionId)>> ReadAsync(IReadOnlyCollection<long> userIds)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var result = new List<(Guid, string, long, long, Guid)>();
        foreach (var userId in userIds.Distinct())
        {
            await redis.Database.SortedSetRemoveRangeByScoreAsync(Key(userId), double.NegativeInfinity, now);
            var entries = await redis.Database.SortedSetRangeByScoreAsync(Key(userId), now, double.PositiveInfinity, Exclude.Start);
            foreach (var entry in entries)
            {
                var parts = entry.ToString().Split(':', 4);
                if (parts.Length == 4 && Guid.TryParseExact(parts[0], "N", out var appId) && long.TryParse(parts[2], out var version)
                    && Guid.TryParseExact(parts[3], "N", out var sessionId))
                    result.Add((appId, parts[1], userId, version, sessionId));
            }
        }
        return result;
    }
}

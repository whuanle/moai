using Maomi;
using StackExchange.Redis;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.Subsystem.Services;

/// <summary>浏览器个人订阅；租约不超过 token 到期时间，Redis 跨实例路由.</summary>
[InjectOnScoped]
public class SubsysNotificationSubscriptions(IRedisDatabase redis)
{
    private static string Key(long userId) => $"subsys:notify:browser:{userId}";
    private static string Member(Guid appId, string connectionId, long version) => $"{appId:N}:{connectionId}:{version}";

    public async Task AddAsync(Guid appId, string connectionId, long userId, long version, DateTimeOffset expires)
    {
        await redis.Database.SortedSetAddAsync(Key(userId), Member(appId, connectionId, version), expires.ToUnixTimeSeconds());
        await redis.Database.KeyExpireAsync(Key(userId), TimeSpan.FromMinutes(6));
    }

    public Task RemoveAsync(Guid appId, string connectionId, long userId, long version)
        => redis.Database.SortedSetRemoveAsync(Key(userId), Member(appId, connectionId, version));

    public async Task<IReadOnlyList<(Guid AppId, string ConnectionId, long UserId, long Version)>> ReadAsync(IReadOnlyCollection<long> userIds)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var result = new List<(Guid, string, long, long)>();
        foreach (var userId in userIds.Distinct())
        {
            await redis.Database.SortedSetRemoveRangeByScoreAsync(Key(userId), double.NegativeInfinity, now);
            var entries = await redis.Database.SortedSetRangeByScoreAsync(Key(userId), now, double.PositiveInfinity, Exclude.Start);
            foreach (var entry in entries)
            {
                var parts = entry.ToString().Split(':', 3);
                if (parts.Length == 3 && Guid.TryParseExact(parts[0], "N", out var appId) && long.TryParse(parts[2], out var version))
                    result.Add((appId, parts[1], userId, version));
            }
        }
        return result;
    }
}

using Maomi;
using MoAI.Infra.Exceptions;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 按接入固定分钟窗口限流，Redis 故障不绕过群发保护.
/// </summary>
[InjectOnScoped]
public class SubsysMessageRateLimiter(IRedisDatabase redis)
{
    /// <summary>
    /// 每接入每分钟最多 30 次发送请求.
    /// </summary>
    /// <param name="appId">接入 id.</param>
    /// <returns>Task.</returns>
    public async Task CheckAsync(Guid appId)
    {
        var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var key = $"subsys:message:rl:{appId:N}:{window}";
        var count = await redis.Database.StringIncrementAsync(key);
        await redis.Database.KeyExpireAsync(key, TimeSpan.FromMinutes(2));
        if (count > 30)
        {
            throw new BusinessException("站内信发送过于频繁.") { StatusCode = 429 };
        }
    }
}

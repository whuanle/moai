using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Maomi;
using Microsoft.Extensions.Logging;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Core.Services;

/// <summary>
/// 子系统能力探测代理：用平台自签 mesh token 调子系统开放面
/// GET {BaseUrl}/api/open/capabilities，结果内存缓存（在线 5 分钟 / 离线 30 秒）；
/// 供团队面「子系统能力」下拉、应用运行时工具装配（经 <see cref="ISubsystemCapabilityProvider"/>）与管理端探针复用；
/// 子系统不向 MoAI 实时注册能力.
/// </summary>
[InjectOnSingleton]
public class SubsystemCapabilityProbe : ISubsystemCapabilityProvider
{
    /// <summary>在线结果缓存时长.</summary>
    private static readonly TimeSpan OnlineTtl = TimeSpan.FromMinutes(5);

    /// <summary>离线结果缓存时长（短 TTL 以便尽快恢复）.</summary>
    private static readonly TimeSpan OfflineTtl = TimeSpan.FromSeconds(30);

    private const string HttpClientName = "MoAI.SubsysOpenFace";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISubsysSelfTokenProvider _selfTokenProvider;
    private readonly ILogger<SubsystemCapabilityProbe> _logger;
    private readonly ConcurrentDictionary<Guid, CacheEntry> _cache = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemCapabilityProbe"/> class.
    /// </summary>
    /// <param name="httpClientFactory">HTTP 客户端工厂.</param>
    /// <param name="selfTokenProvider">平台自签 mesh token.</param>
    /// <param name="logger">日志.</param>
    public SubsystemCapabilityProbe(IHttpClientFactory httpClientFactory, ISubsysSelfTokenProvider selfTokenProvider, ILogger<SubsystemCapabilityProbe> logger)
    {
        _httpClientFactory = httpClientFactory;
        _selfTokenProvider = selfTokenProvider;
        _logger = logger;
    }

    /// <summary>
    /// 探测子系统能力清单（带缓存）.
    /// </summary>
    /// <param name="subsystemId">子系统接入 id（缓存键）.</param>
    /// <param name="baseUrl">子系统基地址（origin）.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>返回探测结果.</returns>
    public async Task<SubsystemCapabilityFetch> ProbeAsync(Guid subsystemId, string baseUrl, CancellationToken cancellationToken = default)
    {
        var origin = baseUrl?.Trim() ?? string.Empty;
        if (origin.Length == 0)
        {
            return new SubsystemCapabilityFetch { Online = false, Error = "未配置基地址." };
        }

        if (_cache.TryGetValue(subsystemId, out var entry) && DateTimeOffset.Now < entry.ExpiresAt)
        {
            return entry.Result;
        }

        var result = await ProbeCoreAsync(origin, cancellationToken);
        var ttl = result.Online ? OnlineTtl : OfflineTtl;
        _cache[subsystemId] = new CacheEntry(result, DateTimeOffset.Now.Add(ttl));
        return result;
    }

    /// <inheritdoc/>
    Task<SubsystemCapabilityFetch> ISubsystemCapabilityProvider.FetchAsync(Guid subsystemId, string baseUrl, CancellationToken cancellationToken)
    {
        return ProbeAsync(subsystemId, baseUrl, cancellationToken);
    }

    /// <summary>
    /// 失效指定子系统缓存（管理端重置/编辑基地址后调用）.
    /// </summary>
    /// <param name="subsystemId">子系统接入 id.</param>
    public void Invalidate(Guid subsystemId) => _cache.TryRemove(subsystemId, out _);

    /// <summary>
    /// 只读缓存：不发起真实探测（管理列表等高频路径用）；无缓存返回 null（= 未探测）.
    /// </summary>
    /// <param name="subsystemId">子系统接入 id.</param>
    /// <returns>缓存结果；未探测为 null.</returns>
    public SubsystemCapabilityFetch? GetCached(Guid subsystemId)
    {
        return _cache.TryGetValue(subsystemId, out var entry) && DateTimeOffset.Now < entry.ExpiresAt ? entry.Result : null;
    }

    private async Task<SubsystemCapabilityFetch> ProbeCoreAsync(string origin, CancellationToken cancellationToken)
    {
        try
        {
            using var httpClient = _httpClientFactory.CreateClient(HttpClientName);
            httpClient.BaseAddress = new Uri(origin);
            httpClient.DefaultRequestHeaders.Authorization = new("Bearer", _selfTokenProvider.GetAccessToken());
            httpClient.Timeout = TimeSpan.FromSeconds(10);

            using var response = await httpClient.GetAsync("/api/open/capabilities", cancellationToken);
            response.EnsureSuccessStatusCode();

            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var catalog = await response.Content.ReadFromJsonAsync<SubsystemCapabilityCatalog>(options, cancellationToken);
            if (catalog == null)
            {
                return new SubsystemCapabilityFetch { Online = false, Error = "响应为空." };
            }

            return new SubsystemCapabilityFetch { Online = true, Catalog = catalog };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Subsystem capability probe failed for {Origin}.", origin);
            return new SubsystemCapabilityFetch { Online = false, Error = ex.Message };
        }
    }

    private sealed record CacheEntry(SubsystemCapabilityFetch Result, DateTimeOffset ExpiresAt);
}

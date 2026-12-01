using MoAI.Subsystem.Models;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 子系统能力清单提供者：代理子系统开放面 GET /api/open/capabilities（mesh token 鉴权，带缓存）。
/// 实现在 Subsystem.Core（探测代理），AI 模块经本接口消费（装配子系统工具），避免反向依赖.
/// </summary>
public interface ISubsystemCapabilityProvider
{
    /// <summary>
    /// 获取子系统能力清单（带缓存）.
    /// </summary>
    /// <param name="subsystemId">子系统接入 id（缓存键）.</param>
    /// <param name="baseUrl">子系统基地址（origin）.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>返回探测结果（Online=false 时 Catalog 为空，Error 说明原因）.</returns>
    Task<SubsystemCapabilityFetch> FetchAsync(Guid subsystemId, string baseUrl, CancellationToken cancellationToken = default);
}

/// <summary>
/// 子系统能力清单获取结果.
/// </summary>
public sealed record SubsystemCapabilityFetch
{
    /// <summary>子系统是否可达且协议响应合法.</summary>
    public bool Online { get; init; }

    /// <summary>失败原因（离线时非空）.</summary>
    public string? Error { get; init; }

    /// <summary>能力清单（在线时非空）.</summary>
    public SubsystemCapabilityCatalog? Catalog { get; init; }
}

using MoAI.Database.Enums;
using MoAI.Subsystem.Models;

namespace MoAI.Subsystem.Queries.Responses;

/// <summary>
/// 系统级接入自省结果（机器面 GET /api/subsys/info）：身份、类型、状态与心跳在线概况.
/// </summary>
public class QuerySubsysAppInfoCommandResponse
{
    /// <summary>
    /// 接入 id.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// 接入标识（appid）.
    /// </summary>
    public string Key { get; init; } = default!;

    /// <summary>
    /// 接入名称.
    /// </summary>
    public string Name { get; init; } = default!;

    /// <summary>
    /// 接入类型：subsystem=子系统 app=应用接入.
    /// </summary>
    public AccessAppType AppType { get; init; }

    /// <summary>
    /// 状态：enabled/disabled.
    /// </summary>
    public AccessAppStatus Status { get; init; }

    /// <summary>
    /// 团队授权范围：allTeams/specifiedTeams（仅子系统行）.
    /// </summary>
    public SubsystemTeamScope TeamScope { get; init; }

    /// <summary>
    /// 已授权团队数（指定团队范围，仅子系统行）.
    /// </summary>
    public int AuthorizedTeamCount { get; init; }

    /// <summary>
    /// 子系统基地址（origin，仅子系统行；存量行回退解析 callback_urls 首项），空串=未开放登录接入.
    /// </summary>
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>
    /// 服务间调用范围（mesh token scope 目录）；空数组=全量放行.
    /// </summary>
    public IReadOnlyList<string> Scopes { get; init; } = [];

    /// <summary>
    /// 委托 SSO 固定回调地址（基地址+/sso/callback，服务端拼接；仅子系统行，未配置为空串）.
    /// </summary>
    public string SsoCallbackUrl { get; init; } = string.Empty;

    /// <summary>
    /// 是否在线（心跳在场集合中有存活实例）.
    /// </summary>
    public bool Online { get; init; }

    /// <summary>
    /// 在线实例数（心跳判定窗口内有心跳的实例个数）.
    /// </summary>
    public int OnlineInstances { get; init; }

    /// <summary>
    /// 事件通道自描述：Hub 路径、REST 补发路径、信封版本与窗口上限.
    /// </summary>
    public AccessEventInfo Events { get; init; } = SubsystemEventContract.Default;
}

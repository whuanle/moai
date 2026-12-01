using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Maomi;
using Microsoft.Agents.AI;
using MoAI.Database.Aggregates;
using MoAI.Database.Entities;

namespace MoAI.AI.Services;

/// <summary>
/// 构建应用 Agent 的上下文（应用/配置/用户/会话）.
/// </summary>
public sealed class AppAgentBuildContext
{
    /// <summary>
    /// 应用.
    /// </summary>
    public AppEntity App { get; init; } = default!;

    /// <summary>
    /// 应用配置，可为空.
    /// </summary>
    public AppAgentConfigEntity? Config { get; init; }

    /// <summary>
    /// 本轮实际对话模型 id（对话端多模型切换后与所选模型一致，未切换=默认模型）；压缩阈值按它推导.
    /// </summary>
    public Guid ChatModelId { get; init; }

    /// <summary>
    /// 应用 id.
    /// </summary>
    public Guid AppId { get; init; }

    /// <summary>
    /// 团队 id.
    /// </summary>
    public int TeamId { get; init; }

    /// <summary>
    /// 用户 id.
    /// </summary>
    public long UserId { get; init; }

    /// <summary>
    /// 会话 id.
    /// </summary>
    public Guid SessionId { get; init; }

    /// <summary>
    /// 绑定的知识库 id.
    /// </summary>
    public IReadOnlyList<long> WikiIds { get; init; } = [];

    /// <summary>
    /// 绑定的知识图谱 id.
    /// </summary>
    public IReadOnlyList<long> GraphIds { get; init; } = [];

    /// <summary>
    /// 绑定的插件 id.
    /// </summary>
    public IReadOnlyList<Guid> PluginIds { get; init; } = [];

    /// <summary>
    /// 绑定为工具的流程应用 id（执行时按其发布快照驱动一轮流程）.
    /// </summary>
    public IReadOnlyList<Guid> WorkflowAppIds { get; init; } = [];

    /// <summary>
    /// 绑定为工具的 Agent 应用 id（执行时按其发布快照无头单轮调用）.
    /// </summary>
    public IReadOnlyList<Guid> AgentAppIds { get; init; } = [];

    /// <summary>
    /// 绑定的子系统能力工具（元素指向子系统开放面 MCP 工具，由 SubsystemAppToolProvider 装配）.
    /// </summary>
    public IReadOnlyList<MoAI.App.Models.AppAgentSubsystemToolBinding> SubsystemTools { get; init; } = [];

    /// <summary>
    /// 绑定的技能 id.
    /// </summary>
    public IReadOnlyList<Guid> SkillIds { get; init; } = [];

    /// <summary>
    /// 工具审批模式（auto/approval，来自对话 SSE 请求头），approval 时重要工具执行前需人工批准.
    /// </summary>
    public string ToolApprovalMode { get; init; } = MoAI.AI.AppToolApprovalContract.ModeAuto;

    /// <summary>
    /// 是否注册前端展示工具（X-Moai-Ui-Tools=1，前端已适配侧边栏渲染时携带）：
    /// ui_ 前缀工具后端桩执行，内容由前端 AG-UI 消费端渲染.
    /// </summary>
    public bool EnableUiTools { get; init; }

    /// <summary>
    /// 是否为子代理装配（主代理 spawn_subagent 创建的实例）：子代理不再注册 spawn 工具（深度固定 1），
    /// 也不注入长期记忆（保持独立干净上下文）.
    /// </summary>
    public bool IsSubAgent { get; init; }

    /// <summary>
    /// 本轮生效的团队智能体（team-agent Phase 2，用户切换或配置默认；未绑定为 null）：
    /// 子代理工具提供者按 <see cref="SnapshotTeamAgent.Subs"/> 逐个注册 subagent_{key} 具名派发工具替代通用 spawn_subagent.
    /// </summary>
    public SnapshotTeamAgent? ActiveTeamAgent { get; init; }
}

/// <summary>
/// 上下文提供者贡献者：把一种能力（知识库 RAG、压缩等）装配成 <see cref="AIContextProvider"/>.
/// </summary>
public interface IAppContextProviderContributor
{
    /// <summary>
    /// 执行顺序，越小越先执行（压缩应放最后）.
    /// </summary>
    int Order { get; }

    /// <summary>
    /// 创建上下文提供者；不适用时返回 null.
    /// </summary>
    /// <param name="context">构建上下文.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>上下文提供者或 null.</returns>
    Task<AIContextProvider?> CreateAsync(AppAgentBuildContext context, CancellationToken cancellationToken);
}

/// <summary>
/// 应用上下文提供者工厂：按 Order 收集所有贡献者，新增能力无需改动工厂.
/// </summary>
[InjectOnScoped]
public sealed class AppContextProviderFactory
{
    private readonly IEnumerable<IAppContextProviderContributor> _contributors;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppContextProviderFactory"/> class.
    /// </summary>
    /// <param name="contributors">上下文提供者贡献者.</param>
    public AppContextProviderFactory(IEnumerable<IAppContextProviderContributor> contributors)
    {
        _contributors = contributors;
    }

    /// <summary>
    /// 构建上下文提供者列表.
    /// </summary>
    /// <param name="context">构建上下文.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>上下文提供者列表.</returns>
    public async Task<IReadOnlyList<AIContextProvider>> BuildAsync(AppAgentBuildContext context, CancellationToken cancellationToken)
    {
        var result = new List<AIContextProvider>();
        foreach (var contributor in System.Linq.Enumerable.OrderBy(_contributors, x => x.Order))
        {
            var provider = await contributor.CreateAsync(context, cancellationToken).ConfigureAwait(false);
            if (provider != null)
            {
                result.Add(provider);
            }
        }

        return result;
    }
}

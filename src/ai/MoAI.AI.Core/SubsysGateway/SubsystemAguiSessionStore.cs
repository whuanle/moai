using System.Threading;
using System.Threading.Tasks;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// AG-UI 临时会话存储（零持久化）：每轮按 threadId 新建内存会话、保存/删除一律空实现——
/// AG-UI 无状态 HTTP 传输，历史由调用方每轮全量回传（子系统临时对话零落库）.
/// </summary>
public sealed class SubsystemAguiSessionStore : AgentSessionStore
{
    /// <inheritdoc/>
    public override async ValueTask<AgentSession> GetSessionAsync(AIAgent agent, string sessionStoreId, CancellationToken cancellationToken = default)
    {
        var session = await agent.CreateSessionAsync(cancellationToken).ConfigureAwait(false);
        session.StateBag.SetValue("moai:subsys:threadId", sessionStoreId);
        return session;
    }

    /// <inheritdoc/>
    public override ValueTask SaveSessionAsync(AIAgent agent, string sessionStoreId, AgentSession session, CancellationToken cancellationToken = default)
    {
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public override ValueTask DeleteSessionAsync(AIAgent agent, string sessionStoreId, CancellationToken cancellationToken = default)
    {
        return ValueTask.CompletedTask;
    }
}

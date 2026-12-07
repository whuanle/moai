using Maomi;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MoAI.AI.Services;
using MoAI.DingTalk.Services;
using MoAI.Feishu.Services;
using MoAI.WeixinWork.Services;

namespace MoAI.AI;

/// <summary>
/// AiCoreModule.
/// </summary>
[InjectModule<AiSharedModule>]
public class AiCoreModule : IModule
{
    /// <inheritdoc/>
    public void ConfigureServices(ServiceContext context)
    {
        // AG-UI 服务端（JSON 选项/SSE 管线）
        context.Services.AddAGUIServer();

        // 过程内容（DataContent，媒体类型标记）→ AG-UI CustomEvent：
        // moai.workflow = 流程应用执行过程；moai.subagent = 子智能体派发过程（AppAgentDispatcher 旁路合并注入）
        context.Services.Configure<AGUI.Server.AGUIStreamOptions>(options =>
        {
            options.MapContent(content => content is Microsoft.Extensions.AI.DataContent data
                ? MapProcessContent(data)
                : null);
        });

        // 动态派发 Agent：单实例，按请求路由 appId + 用户 + 会话装配真正的应用 Agent
        context.Services.AddKeyedSingleton<AIAgent>(AppAgentConstants.AgentName, (sp, _) =>
        {
            var loggerFactory = sp.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>();
            var shell = new ChatClientAgent(
                new NoopChatClient(),
                new ChatClientAgentOptions { Name = AppAgentConstants.AgentName },
                loggerFactory);

            return new AppAgentDispatcher(shell, sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Services.AppAgentDispatcher>>());
        });

        // 会话存储：热态 Redis + 完成后落库（与 Agent 名称同 key）
        context.Services.AddKeyedSingleton<AgentSessionStore>(AppAgentConstants.AgentName, (sp, _) =>
            new AppAgentSessionStore(sp.GetRequiredService<IServiceScopeFactory>()));

        // 子系统 AG-UI 模型面：keyed 派发 Agent + 零持久化会话存储（每请求按头装配模型壳）
        context.Services.AddKeyedSingleton<AIAgent>(SubsystemAguiEndpointMapper.AgentName, (sp, _) =>
        {
            var loggerFactory = sp.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>();
            var shell = new ChatClientAgent(
                new MoAI.AI.Services.NoopChatClient(),
                new ChatClientAgentOptions { Name = SubsystemAguiEndpointMapper.AgentName },
                loggerFactory);

            return new SubsysGateway.SubsystemAguiDispatcher(
                shell,
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<SubsysGateway.SubsystemAguiDispatcher>>());
        });
        context.Services.AddKeyedSingleton<AgentSessionStore>(SubsystemAguiEndpointMapper.AgentName, (_, _) =>
            new SubsysGateway.SubsystemAguiSessionStore());

        // ACP 运行注册表：session/cancel 跨请求中断进行中的一轮对话（单例共享）
        context.Services.AddSingleton<MoAI.AI.Acp.AppAcpRunRegistry>();

        // A2A 任务注册表：tasks/get 查询与 tasks/cancel 跨请求中断（单例共享，进程内尽力而为）
        context.Services.AddSingleton<MoAI.AI.A2a.AppA2aTaskRegistry>();

        // 会话热态用量只读门面：跨模块（App.Core）读取热态 token 累计，与 AppChatHotStore 共享同一单例
        context.Services.AddSingleton<MoAI.AI.Services.IAgentChatUsageReader>(sp =>
            sp.GetRequiredService<MoAI.AI.Services.AppChatHotStore>());

        // 应用安全审计：单例事件通道 + 后台批量落库（app_security_event）
        context.Services.AddSingleton<MoAI.AI.Services.AppSecurityAuditChannel>();
        context.Services.AddHostedService<MoAI.AI.Services.AppSecurityAuditStoreService>();

        // 沙箱回收定时任务（依赖 Hangfire，若未注册 IRecurringJobManager 则该服务不生效）
        context.Services.AddHostedService<MoAI.AI.Services.SandboxReaperRegistrationService>();

        // 应用渠道的飞书消息处理器（群聊/私聊消息 → 应用 Agent → 回复）；单例：内部按 chat_id 加锁串行
        context.Services.AddSingleton<IFeishuEventHandler, AppFeishuMessageHandler>();

        // 应用渠道的钉钉消息处理器（群聊/私聊消息 → 应用 Agent → 回复）；单例：内部按 conversationId 加锁串行
        context.Services.AddSingleton<IDingTalkEventHandler, AppDingTalkMessageHandler>();

        // 应用渠道的企业微信消息处理器（单聊/群聊消息 → 应用 Agent → 回复）；单例：内部按会话 key 加锁串行
        context.Services.AddSingleton<IWeixinWorkEventHandler, AppWeixinWorkMessageHandler>();
    }

    /// <summary>
    /// 把过程类 DataContent 映射为对应命名的 AG-UI CustomEvent；非过程媒体类型返回 null（走默认映射）.
    /// </summary>
    /// <param name="data">数据内容.</param>
    /// <returns>自定义事件数组，或 null.</returns>
    private static AGUI.Abstractions.CustomEvent[]? MapProcessContent(Microsoft.Extensions.AI.DataContent data)
    {
        if (data.MediaType == WorkflowChatStreamContract.DataMediaType)
        {
            return
            [
                new AGUI.Abstractions.CustomEvent
                {
                    Name = WorkflowChatStreamContract.EventName,
                    Value = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(data.Data.Span),
                },
            ];
        }

        if (data.MediaType == SubAgentChatStreamContract.DataMediaType)
        {
            return
            [
                new AGUI.Abstractions.CustomEvent
                {
                    Name = SubAgentChatStreamContract.EventName,
                    Value = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(data.Data.Span),
                },
            ];
        }

        return null;
    }
}

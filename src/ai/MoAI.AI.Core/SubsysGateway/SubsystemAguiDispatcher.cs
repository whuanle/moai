using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MoAI.AIChannel.Services;
using MoAI.AI.Services;
using MoAI.AI.SubsysGateway;
using MoAI.Database;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// AG-UI 模型壳 Agent 工厂（子系统 AG-UI 面）：每请求按头装配「纯模型」ChatClientAgent——
/// 无自有工具、无会话态（AG-UI 每轮全量回传），模型调用经既有渠道管线并计入子系统用量.
/// 请求约定（与 Responses 网关同族头）：X-Moai-Team-Id 必填、X-Moai-On-Behalf-Of 可选、
/// X-Moai-Model-Id 必填（本轮模型）；input 中的 system 消息即调用方提示词，原样透传.
/// </summary>
public sealed class SubsystemAguiDispatcher : DelegatingAIAgent
{
    private const string CallerContextItemKey = "MoAI.SubsysCallerContext";
    private const string TeamIdHeader = "X-Moai-Team-Id";
    private const string OnBehalfOfHeader = "X-Moai-On-Behalf-Of";
    private const string ModelIdHeader = "X-Moai-Model-Id";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SubsystemAguiDispatcher> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemAguiDispatcher"/> class.
    /// </summary>
    /// <param name="sessionShell">会话壳占位 Agent（AG-UI 宿主会话序列化兼容）.</param>
    /// <param name="scopeFactory">作用域工厂.</param>
    /// <param name="logger">日志.</param>
    public SubsystemAguiDispatcher(AIAgent sessionShell, IServiceScopeFactory scopeFactory, ILogger<SubsystemAguiDispatcher> logger)
        : base(sessionShell)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        try
        {
            var inner = await ResolveInnerAsync(scope, cancellationToken).ConfigureAwait(false);
            return await inner.RunAsync(messages, session, options, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "子系统 AG-UI 运行失败（非流式）.");
            return new AgentResponse(new ChatMessage(ChatRole.Assistant, Describe(ex)));
        }
    }

    /// <inheritdoc/>
    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();

        AIAgent? inner = null;
        string? resolveError = null;
        try
        {
            inner = await ResolveInnerAsync(scope, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "子系统 AG-UI 装配失败（resolve 阶段）.");
            resolveError = Describe(ex);
        }

        if (resolveError != null)
        {
            yield return new AgentResponseUpdate(ChatRole.Assistant, resolveError);
            yield break;
        }

        // 运行期异常转可见文本，避免 SSE 中断空回复（AppAgentDispatcher 同口径）
        var enumerator = inner!.RunStreamingAsync(messages, session, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
        await using (enumerator.ConfigureAwait(false))
        {
            while (true)
            {
                AgentResponseUpdate? update = null;
                string? runError = null;
                var runFinished = false;
                try
                {
                    var has = await enumerator.MoveNextAsync().ConfigureAwait(false);
                    if (!has)
                    {
                        runFinished = true;
                    }
                    else
                    {
                        update = enumerator.Current;
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    runError = "模型响应超时，请稍后再试.";
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "子系统 AG-UI 运行失败（run 阶段）.");
                    runError = Describe(ex);
                }

                if (runError != null)
                {
                    yield return new AgentResponseUpdate(ChatRole.Assistant, runError);
                    yield break;
                }

                if (runFinished)
                {
                    break;
                }

                if (update != null)
                {
                    yield return update;
                }
            }
        }
    }

    private static string Describe(Exception ex)
        => ex is BusinessException be ? be.Message : "模型调用失败，请稍后重试.";

    /// <summary>
    /// 按请求装配「纯模型」ChatClientAgent：mesh 调用方 → 团队门禁/限流 → 模型解析 → 渠道管线 + 子系统用量计数.
    /// </summary>
    private static async Task<AIAgent> ResolveInnerAsync(IServiceScope scope, CancellationToken cancellationToken)
    {
        var serviceProvider = scope.ServiceProvider;
        var http = serviceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext
            ?? throw new BusinessException("缺少请求上下文.") { StatusCode = 400 };

        var caller = (http.Items.TryGetValue(CallerContextItemKey, out var value) && value is SubsysCallerContext c ? c : null)
            ?? throw new BusinessException("缺少接入调用方上下文.") { StatusCode = 401 };

        if (!SubsysGatewayGuards.TryGetTeamId(http.Request.Headers, out var teamId))
        {
            throw new BusinessException($"请求头 {TeamIdHeader} 必须为有效团队 id.") { StatusCode = 400 };
        }

        var onBehalfOf = 0L;
        var onBehalfOfRaw = http.Request.Headers[OnBehalfOfHeader].ToString();
        if (!string.IsNullOrWhiteSpace(onBehalfOfRaw)
            && (!long.TryParse(onBehalfOfRaw, out onBehalfOf) || onBehalfOf <= 0))
        {
            throw new BusinessException($"请求头 {OnBehalfOfHeader} 必须为有效用户 id.") { StatusCode = 400 };
        }

        if (!Guid.TryParse(http.Request.Headers[ModelIdHeader].ToString(), out var modelId))
        {
            throw new BusinessException($"请求头 {ModelIdHeader} 必须为 MoAI 模型 id（目录见 /api/subsys/system/models/list）.") { StatusCode = 400 };
        }

        var databaseContext = serviceProvider.GetRequiredService<DatabaseContext>();
        if (teamId > 0 && !await SubsysGatewayGuards.IsTeamAuthorizedAsync(databaseContext, caller.Id, teamId, cancellationToken).ConfigureAwait(false))
        {
            throw new BusinessException("该团队不在接入的授权范围内.") { StatusCode = 403 };
        }

        var redisDatabase = serviceProvider.GetRequiredService<StackExchange.Redis.Extensions.Core.Abstractions.IRedisDatabase>();
        if (!await SubsysGatewayGuards.TryAcquireRateBudgetAsync(redisDatabase, caller.Id, cancellationToken).ConfigureAwait(false))
        {
            throw new BusinessException("请求超过接入的每分钟调用预算.") { StatusCode = 429 };
        }

        var modelResolver = serviceProvider.GetRequiredService<IAiModelResolver>();
        var pair = await SubsysGatewayGuards.ResolveModelAsync(databaseContext, modelResolver, modelId, teamId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessException(teamId > 0 ? "模型不存在或对该团队不可用." : "模型不存在或已停用.") { StatusCode = 404 };

        _ = TouchLastUsedAsync(databaseContext, caller.Id, cancellationToken);

        var chatClientProvider = serviceProvider.GetRequiredService<IChatClientProvider>();
        var usageCounter = serviceProvider.GetRequiredService<IAiModelUsageCounter>();
        var innerClient = await chatClientProvider.GetChatClientAsync(pair.Model, pair.Channel, cancellationToken).ConfigureAwait(false);
        var client = new SubsystemModelUsageChatClient(innerClient, usageCounter, modelId, teamId, onBehalfOf, caller.Id);

        // 模型壳：无工具、无指令（input 中的 system 消息即调用方提示词）
        return new ChatClientAgent(client, name: "moai-subsystem-model");
    }

    /// <summary>最近使用时间节流刷新（60s 内不重复写；尽力而为）.</summary>
    private static async Task TouchLastUsedAsync(DatabaseContext databaseContext, Guid accessAppId, CancellationToken cancellationToken)
    {
        try
        {
            await databaseContext.WhereUpdateAsync(
                databaseContext.AccessApps.Where(x => x.Id == accessAppId && (x.LastUsedTime == null || x.LastUsedTime < DateTimeOffset.Now.AddMinutes(-1))),
                x => x.SetProperty(a => a.LastUsedTime, DateTimeOffset.Now));
        }
        catch (Exception)
        {
            // 尽力而为：网关调用失败与否不取决于审计时间戳
        }
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using MoAI.AIChannel.Services;
using MoAI.Database.Enums;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// 子系统模型网关用量捕获：模型响应中的 usage 记入 AI 模型计数管道
/// （UseType=Subsystem，use_resource_id=接入 id），无会话热态——网关不落会话与消息.
/// </summary>
public sealed class SubsystemModelUsageChatClient : DelegatingChatClient
{
    private readonly IAiModelUsageCounter _usageCounter;
    private readonly Guid _modelId;
    private readonly int _teamId;
    private readonly long _userId;
    private readonly Guid _accessAppId;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemModelUsageChatClient"/> class.
    /// </summary>
    /// <param name="innerClient">内层对话客户端.</param>
    /// <param name="usageCounter">模型使用计数器.</param>
    /// <param name="modelId">模型 id.</param>
    /// <param name="teamId">团队 id.</param>
    /// <param name="userId">归属用户 id（on-behalf-of，缺省 0=归属子系统）.</param>
    /// <param name="accessAppId">调用方接入 id（use_resource_id）.</param>
    public SubsystemModelUsageChatClient(
        IChatClient innerClient,
        IAiModelUsageCounter usageCounter,
        Guid modelId,
        int teamId,
        long userId,
        Guid accessAppId)
        : base(innerClient)
    {
        _usageCounter = usageCounter;
        _modelId = modelId;
        _teamId = teamId;
        _userId = userId;
        _accessAppId = accessAppId;
    }

    /// <inheritdoc/>
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        var usage = response.Usage;
        await RecordAsync(
            (int)(usage?.InputTokenCount ?? 0),
            (int)(usage?.OutputTokenCount ?? 0),
            (int)(usage?.CachedInputTokenCount ?? 0),
            cancellationToken).ConfigureAwait(false);
        return response;
    }

    /// <inheritdoc/>
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var prompt = 0;
        var completion = 0;
        var cached = 0;

        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            if (update.Contents is not null)
            {
                foreach (var usage in update.Contents.OfType<UsageContent>())
                {
                    if (usage.Details?.InputTokenCount is long input)
                    {
                        prompt = (int)input;
                    }

                    if (usage.Details?.OutputTokenCount is long output)
                    {
                        completion = (int)output;
                    }

                    if (usage.Details?.CachedInputTokenCount is long cachedTokens)
                    {
                        cached = (int)cachedTokens;
                    }
                }
            }

            yield return update;
        }

        await RecordAsync(prompt, completion, cached, cancellationToken).ConfigureAwait(false);
    }

    private async Task RecordAsync(int promptTokens, int completionTokens, int cachedTokens, CancellationToken cancellationToken)
    {
        if (promptTokens <= 0 && completionTokens <= 0)
        {
            return;
        }

        await _usageCounter.IncrementAsync(
            _modelId,
            _teamId,
            _userId,
            (int)AiModelUseType.Subsystem,
            _accessAppId,
            promptTokens,
            completionTokens,
            cachedTokens,
            cancellationToken).ConfigureAwait(false);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Maomi;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using MoAI.AIChannel.Services;
using MoAI.AI.Services;
using MoAI.Database;
using MoAI.Database.Enums;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// 子系统模型网关（/api/subsys/ai/v1/responses，OpenAI Responses 兼容）：
/// MoAI 只提供模型调用面，不提供 agent/会话编排——子系统自建 agent，每次请求自包含全量上下文，
/// 网关把 Responses 协议翻译到内部 IChatClient（任意已接入渠道可用），不落会话与消息。
/// 归属口径：UseType=Subsystem、use_resource_id=接入 id；<c>X-Moai-On-Behalf-Of</c> 头可归属到真实用户；
/// <c>X-Moai-Team-Id</c> 头指定模型授权/配额团队（须在接入团队范围内）。
/// 鉴权（mesh token + ai:invoke scope）由 SubsysAccessMiddleware 在管道中完成，本服务只读调用方上下文.
/// </summary>
[InjectOnScoped]
public class SubsystemModelGatewayService
{
    private const string CallerContextItemKey = "MoAI.SubsysCallerContext";

    private const string TeamIdHeader = "X-Moai-Team-Id";

    private const string OnBehalfOfHeader = "X-Moai-On-Behalf-Of";

    /// <summary>每接入每分钟请求预算（固定窗口）.</summary>
    private const int RateLimitPerMinute = 120;

    private static readonly JsonSerializerOptions RequestJsonOptions = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly JsonSerializerOptions ResponseJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly DatabaseContext _databaseContext;
    private readonly IAiModelResolver _aiModelResolver;
    private readonly IChatClientProvider _chatClientProvider;
    private readonly IAiModelUsageCounter _usageCounter;
    private readonly IRedisDatabase _redisDatabase;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemModelGatewayService"/> class.
    /// </summary>
    public SubsystemModelGatewayService(
        DatabaseContext databaseContext,
        IAiModelResolver aiModelResolver,
        IChatClientProvider chatClientProvider,
        IAiModelUsageCounter usageCounter,
        IRedisDatabase redisDatabase)
    {
        _databaseContext = databaseContext;
        _aiModelResolver = aiModelResolver;
        _chatClientProvider = chatClientProvider;
        _usageCounter = usageCounter;
        _redisDatabase = redisDatabase;
    }

    /// <summary>
    /// 处理网关请求（端点直通 HttpContext，SSE 由本服务写出）.
    /// </summary>
    /// <param name="context">HTTP 上下文.</param>
    /// <returns>异步任务.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var caller = context.Items.TryGetValue(CallerContextItemKey, out var value) && value is SubsysCallerContext c ? c : null;
        if (caller == null)
        {
            await WriteErrorAsync(context, 401, "invalid_request_error", "invalid_token", "缺少接入调用方上下文.");
            return;
        }

        if (!int.TryParse(context.Request.Headers[TeamIdHeader].ToString(), out var teamId) || teamId <= 0)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "missing_team_id", $"请求头 {TeamIdHeader} 必须为有效团队 id.");
            return;
        }

        var onBehalfOf = 0L;
        var onBehalfOfRaw = context.Request.Headers[OnBehalfOfHeader].ToString();
        if (!string.IsNullOrWhiteSpace(onBehalfOfRaw)
            && (!long.TryParse(onBehalfOfRaw, out onBehalfOf) || onBehalfOf <= 0))
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_on_behalf_of", $"请求头 {OnBehalfOfHeader} 必须为有效用户 id.");
            return;
        }

        // 团队范围门禁：全员可用 / 指定团队授权列表
        if (!await IsTeamAuthorizedAsync(caller.Id, teamId, context.RequestAborted))
        {
            await WriteErrorAsync(context, 403, "permission_error", "team_not_authorized", "该团队不在接入的授权范围内.");
            return;
        }

        SubsysResponsesRequest request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<SubsysResponsesRequest>(RequestJsonOptions, context.RequestAborted)
                ?? throw new JsonException("body is null");
        }
        catch (JsonException)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_body", "请求体不是合法的 Responses 协议 JSON.");
            return;
        }

        if (!Guid.TryParse(request.Model, out var modelId))
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_model", "model 须为 MoAI 模型 id（Guid，目录见 /api/subsys/system/models/list）.");
            return;
        }

        if (!await TryAcquireRateBudgetAsync(caller.Id, context.RequestAborted))
        {
            await WriteErrorAsync(context, 429, "rate_limit_error", "rate_limit_exceeded", "请求超过接入的每分钟调用预算.");
            return;
        }

        var pair = await _aiModelResolver.ResolveByIdAsync(modelId, teamId, context.RequestAborted);
        if (pair == null)
        {
            await WriteErrorAsync(context, 404, "not_found_error", "model_not_found", "模型不存在或对该团队不可用.");
            return;
        }

        List<ChatMessage> messages;
        try
        {
            messages = MapMessages(request);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_input", "input 不是合法的消息内容.");
            return;
        }

        // 最近使用时间节流刷新（60s 内不重复写）
        _ = TouchLastUsedAsync(caller.Id, context.RequestAborted);

        var innerClient = await _chatClientProvider.GetChatClientAsync(pair.Value.Model, pair.Value.Channel, context.RequestAborted);
        var client = new SubsystemModelUsageChatClient(innerClient, _usageCounter, modelId, teamId, onBehalfOf, caller.Id);
        var options = new ChatOptions
        {
            Temperature = request.Temperature,
            TopP = request.TopP,
            MaxOutputTokens = request.MaxOutputTokens,
        };

        var responseId = $"resp_{Guid.CreateVersion7():N}";
        var messageId = $"msg_{Guid.CreateVersion7():N}";

        try
        {
            if (request.Stream)
            {
                await StreamAsync(context, client, messages, options, responseId, messageId, request.Model, context.RequestAborted);
            }
            else
            {
                var response = await client.GetResponseAsync(messages, options, context.RequestAborted);
                var usage = response.Usage == null
                    ? null
                    : BuildUsage(
                        response.Usage.InputTokenCount ?? 0,
                        response.Usage.OutputTokenCount ?? 0,
                        response.Usage.CachedInputTokenCount ?? 0);
                await WriteJsonAsync(context, 200, ToResponseObject(responseId, messageId, request.Model, response.Text ?? string.Empty, usage, status: "completed"));
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 客户端断开（SSE 取消属正常路径），连接已不可写
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            if (context.Response.HasStarted)
            {
                await WriteSseEventAsync(context, "error", new { type = "error", code = "provider_unavailable", message = "模型渠道调用失败." }, CancellationToken.None);
            }
            else
            {
                await WriteErrorAsync(context, 502, "provider_error", "provider_unavailable", "模型渠道调用失败.");
            }
        }
    }

    /// <summary>
    /// 团队范围门禁：TeamScope=全员 放行；指定团队查授权表.
    /// </summary>
    private async Task<bool> IsTeamAuthorizedAsync(Guid accessAppId, int teamId, CancellationToken cancellationToken)
    {
        var app = await _databaseContext.AccessApps
            .AsNoTracking()
            .Where(x => x.Id == accessAppId)
            .Select(x => new { x.TeamScope })
            .FirstOrDefaultAsync(cancellationToken);
        if (app == null)
        {
            return false;
        }

        if (app.TeamScope == SubsystemTeamScope.AllTeams)
        {
            return true;
        }

        return await _databaseContext.SubsystemTeamAuths
            .AsNoTracking()
            .AnyAsync(x => x.SubsystemId == accessAppId && x.TeamId == teamId, cancellationToken);
    }

    /// <summary>
    /// 每接入固定窗口（60s）请求预算：Redis INCR + EXPIRE.
    /// </summary>
    private async Task<bool> TryAcquireRateBudgetAsync(Guid accessAppId, CancellationToken cancellationToken)
    {
        var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var key = $"subsysgw:rl:{accessAppId:N}:{window}";
        var database = _redisDatabase.Database;
        var count = await database.StringIncrementAsync(key);
        if (count == 1)
        {
            await database.KeyExpireAsync(key, TimeSpan.FromSeconds(120));
        }

        return count <= RateLimitPerMinute;
    }

    /// <summary>
    /// 最近使用时间节流刷新（后台尽力而为，失败不影响主流程）.
    /// </summary>
    private async Task TouchLastUsedAsync(Guid accessAppId, CancellationToken cancellationToken)
    {
        try
        {
            await _databaseContext.WhereUpdateAsync(
                _databaseContext.AccessApps.Where(x => x.Id == accessAppId && (x.LastUsedTime == null || x.LastUsedTime < DateTimeOffset.Now.AddMinutes(-1))),
                x => x.SetProperty(a => a.LastUsedTime, DateTimeOffset.Now));
        }
        catch (Exception)
        {
            // 尽力而为：网关调用失败与否不取决于审计时间戳
        }
    }

    /// <summary>
    /// Responses 协议 → ChatMessage 列表：instructions 映射 system；input 支持字符串与消息数组.
    /// </summary>
    private static List<ChatMessage> MapMessages(SubsysResponsesRequest request)
    {
        var messages = new List<ChatMessage>();
        if (!string.IsNullOrWhiteSpace(request.Instructions))
        {
            messages.Add(new ChatMessage(ChatRole.System, request.Instructions));
        }

        if (request.Input.ValueKind == JsonValueKind.String)
        {
            messages.Add(new ChatMessage(ChatRole.User, request.Input.GetString() ?? string.Empty));
            return messages;
        }

        if (request.Input.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("input must be a string or an array");
        }

        foreach (var item in request.Input.EnumerateArray())
        {
            var type = item.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
            if (!string.Equals(type, "message", StringComparison.Ordinal))
            {
                // function_call_output / reasoning 等项网关不支持（无工具编排），忽略
                continue;
            }

            var role = item.TryGetProperty("role", out var roleElement) ? roleElement.GetString() : "user";
            var chatRole = role switch
            {
                "system" or "developer" => ChatRole.System,
                "assistant" => ChatRole.Assistant,
                _ => ChatRole.User,
            };

            var text = ExtractText(item.TryGetProperty("content", out var contentElement) ? contentElement : default);
            messages.Add(new ChatMessage(chatRole, text));
        }

        return messages;
    }

    /// <summary>
    /// 聚合内容字段的文本部分（字符串或内容数组，图片/文件等非文本项忽略）.
    /// </summary>
    private static string ExtractText(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        if (content.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var part in content.EnumerateArray())
        {
            var partType = part.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
            if ((partType == "input_text" || partType == "output_text" || partType == "text" || partType == "refusal")
                && part.TryGetProperty("text", out var textElement)
                && textElement.ValueKind == JsonValueKind.String)
            {
                builder.Append(textElement.GetString());
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// SSE 流式响应：response.created → output_item.added → content_part.added → output_text.delta* → done 系列 → response.completed.
    /// </summary>
    private async Task StreamAsync(
        HttpContext context,
        IChatClient client,
        List<ChatMessage> messages,
        ChatOptions options,
        string responseId,
        string messageId,
        string model,
        CancellationToken cancellationToken)
    {
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        var inProgress = ToResponseObject(responseId, messageId, model, string.Empty, null, status: "in_progress");
        await WriteSseEventAsync(context, "response.created", new { type = "response.created", response = inProgress }, cancellationToken);
        await WriteSseEventAsync(context, "response.in_progress", new { type = "response.in_progress", response = inProgress }, cancellationToken);

        await WriteSseEventAsync(context, "response.output_item.added", new
        {
            type = "response.output_item.added",
            output_index = 0,
            item = new { id = messageId, type = "message", status = "in_progress", role = "assistant", content = Array.Empty<object>() },
        }, cancellationToken);
        await WriteSseEventAsync(context, "response.content_part.added", new
        {
            type = "response.content_part.added",
            item_id = messageId,
            output_index = 0,
            content_index = 0,
            part = new { type = "output_text", text = string.Empty, annotations = Array.Empty<object>() },
        }, cancellationToken);

        var builder = new StringBuilder();
        long promptTokens = 0;
        long completionTokens = 0;
        long cachedTokens = 0;

        await foreach (var update in client.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            if (update.Contents is not null)
            {
                foreach (var usage in update.Contents.OfType<UsageContent>())
                {
                    if (usage.Details?.InputTokenCount is long input)
                    {
                        promptTokens = input;
                    }

                    if (usage.Details?.OutputTokenCount is long output)
                    {
                        completionTokens = output;
                    }

                    if (usage.Details?.CachedInputTokenCount is long cached)
                    {
                        cachedTokens = cached;
                    }
                }
            }

            var delta = update.Text;
            if (string.IsNullOrEmpty(delta))
            {
                continue;
            }

            builder.Append(delta);
            await WriteSseEventAsync(context, "response.output_text.delta", new
            {
                type = "response.output_text.delta",
                item_id = messageId,
                output_index = 0,
                content_index = 0,
                delta,
            }, cancellationToken);
        }

        var text = builder.ToString();

        await WriteSseEventAsync(context, "response.output_text.done", new
        {
            type = "response.output_text.done",
            item_id = messageId,
            output_index = 0,
            content_index = 0,
            text,
        }, cancellationToken);
        await WriteSseEventAsync(context, "response.content_part.done", new
        {
            type = "response.content_part.done",
            item_id = messageId,
            output_index = 0,
            content_index = 0,
            part = new { type = "output_text", text, annotations = Array.Empty<object>() },
        }, cancellationToken);
        await WriteSseEventAsync(context, "response.output_item.done", new
        {
            type = "response.output_item.done",
            output_index = 0,
            item = new { id = messageId, type = "message", status = "completed", role = "assistant", content = new[] { new { type = "output_text", text, annotations = Array.Empty<object>() } } },
        }, cancellationToken);

        var completed = ToResponseObject(responseId, messageId, model, text, promptTokens + completionTokens > 0 ? BuildUsage(promptTokens, completionTokens, cachedTokens) : null, status: "completed");
        await WriteSseEventAsync(context, "response.completed", new { type = "response.completed", response = completed }, cancellationToken);
    }

    private static SubsysResponsesUsage BuildUsage(long promptTokens, long completionTokens, long cachedTokens)
    {
        return new SubsysResponsesUsage
        {
            InputTokens = (int)promptTokens,
            InputTokensDetails = new SubsysResponsesUsageInputDetails { CachedTokens = (int)cachedTokens },
            OutputTokens = (int)completionTokens,
            TotalTokens = (int)(promptTokens + completionTokens),
        };
    }

    private static SubsysResponsesResponse ToResponseObject(string responseId, string messageId, string model, string text, SubsysResponsesUsage? usage, string status)
    {
        return new SubsysResponsesResponse
        {
            Id = responseId,
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Status = status,
            Model = model,
            Output =
            [
                new SubsysResponsesOutputItem
                {
                    Id = messageId,
                    Content = [new SubsysResponsesContentPart { Text = text }],
                },
            ],
            Usage = usage,
        };
    }

    private static async Task WriteSseEventAsync(HttpContext context, string eventName, object payload, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(payload, ResponseJsonOptions);
        await context.Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", Encoding.UTF8, cancellationToken);
        await context.Response.Body.FlushAsync(cancellationToken);
    }

    private static async Task WriteJsonAsync(HttpContext context, int statusCode, object payload)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, ResponseJsonOptions), context.RequestAborted);
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string type, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = new SubsysOpenAiErrorEnvelope { Error = { Code = code, Message = message } };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, ResponseJsonOptions), context.RequestAborted);
    }
}

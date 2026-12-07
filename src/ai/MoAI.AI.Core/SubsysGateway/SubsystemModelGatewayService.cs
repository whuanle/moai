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
using Microsoft.Extensions.Logging;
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
/// <c>X-Moai-Team-Id</c> 头指定模型授权团队（须在接入团队范围内）；省略为系统机器资源模式。
/// 鉴权（mesh token + ai:invoke scope）由 SubsysAccessMiddleware 在管道中完成，本服务只读调用方上下文.
/// </summary>
[InjectOnScoped]
public class SubsystemModelGatewayService
{
    private const string CallerContextItemKey = "MoAI.SubsysCallerContext";

    private const string TeamIdHeader = "X-Moai-Team-Id";

    private const string OnBehalfOfHeader = "X-Moai-On-Behalf-Of";

    /// <summary>会话模式：临时会话 id 头（可选；携带后 input 语义 = 本轮增量，网关在 Redis 热态合并历史，零落库）.</summary>
    private const string ConversationIdHeader = "X-Moai-Conversation-Id";

    /// <summary>会话重置头（可选；=1 时清空既有热态历史后以本次 input 重建，用于回滚/清空场景）.</summary>
    private const string ConversationResetHeader = "X-Moai-Conversation-Reset";

    /// <summary>
    /// 思考开关头（可选；=disabled 时对上游注入思考关闭参数，快速模式）：
    /// 子系统对话端开关透传，经 <see cref="ThinkingDisabledRequestPolicy"/> 改写上游请求体.
    /// </summary>
    private const string ThinkingHeader = ThinkingDisabledRequestPolicy.HeaderName;

    /// <summary>思考开关头取值：关闭思考.</summary>
    private const string ThinkingDisabledValue = ThinkingDisabledRequestPolicy.HeaderValueDisabled;

    /// <summary>会话热态 TTL（滑动）：临时对话零落库，超时自动蒸发.</summary>
    private static readonly TimeSpan ConversationTtl = TimeSpan.FromHours(2);

    /// <summary>会话历史条目上限（超出丢弃最旧，防热态膨胀）.</summary>
    private const int ConversationMaxItems = 200;

    /// <summary>每接入每分钟请求预算（固定窗口）.</summary>
    private const int RateLimitPerMinute = 120;

    private static readonly JsonSerializerOptions RequestJsonOptions = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly JsonSerializerOptions ResponseJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly DatabaseContext _databaseContext;
    private readonly IAiModelResolver _aiModelResolver;
    private readonly IChatClientProvider _chatClientProvider;
    private readonly IAiModelUsageCounter _usageCounter;
    private readonly IRedisDatabase _redisDatabase;
    private readonly ILogger<SubsystemModelGatewayService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemModelGatewayService"/> class.
    /// </summary>
    public SubsystemModelGatewayService(
        DatabaseContext databaseContext,
        IAiModelResolver aiModelResolver,
        IChatClientProvider chatClientProvider,
        IAiModelUsageCounter usageCounter,
        IRedisDatabase redisDatabase,
        ILogger<SubsystemModelGatewayService> logger)
    {
        _databaseContext = databaseContext;
        _aiModelResolver = aiModelResolver;
        _chatClientProvider = chatClientProvider;
        _usageCounter = usageCounter;
        _redisDatabase = redisDatabase;
        _logger = logger;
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

        if (!SubsysGatewayGuards.TryGetTeamId(context.Request.Headers, out var teamId))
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

        // 快速模式（可选）：X-Moai-Thinking: disabled → 渠道请求体注入思考关闭参数（GLM/Qwen/OpenAI 兼容三参数族）
        var thinkingDisabled = string.Equals(context.Request.Headers[ThinkingHeader].ToString(), ThinkingDisabledValue, StringComparison.OrdinalIgnoreCase);

        // 团队范围门禁：全员可用 / 指定团队授权列表
        if (teamId > 0 && !await IsTeamAuthorizedAsync(caller.Id, teamId, context.RequestAborted))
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

        var pair = await SubsysGatewayGuards.ResolveModelAsync(_databaseContext, _aiModelResolver, modelId, teamId, context.RequestAborted);
        if (pair == null)
        {
            await WriteErrorAsync(context, 404, "not_found_error", "model_not_found", teamId > 0 ? "模型不存在或对该团队不可用." : "模型不存在或已停用.");
            return;
        }

        // 会话模式（可选）：携带 X-Moai-Conversation-Id 时 input = 本轮增量，
        // 网关从 Redis 热态加载既有历史合并为全量发上游（消费者无需每轮回传历史）；零落库、TTL 滑动
        var conversationId = context.Request.Headers[ConversationIdHeader].ToString();
        var conversationReset = context.Request.Headers[ConversationResetHeader].ToString() == "1";
        List<JsonElement> inputItems;
        List<JsonElement> storedItems = [];
        if (!string.IsNullOrWhiteSpace(conversationId))
        {
            if (conversationId.Length > 64 || !System.Text.RegularExpressions.Regex.IsMatch(conversationId, "^[A-Za-z0-9_-]+$"))
            {
                await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_conversation_id", $"请求头 {ConversationIdHeader} 须为 ≤64 位的字母/数字/下划线/短横线.");
                return;
            }

            storedItems = await LoadConversationAsync(caller.Id, conversationId, context.RequestAborted);
            if (conversationReset)
            {
                storedItems = [];
            }
        }

        try
        {
            inputItems = GetInputItems(request);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_input", "input 不是合法的消息内容.");
            return;
        }

        // previous_response_id（OpenAI SDK 工具续跑语义）：装载该响应的累积上下文，与本次增量合并
        List<JsonElement> previousContext = [];
        if (!string.IsNullOrWhiteSpace(request.PreviousResponseId))
        {
            previousContext = await LoadResponseContextAsync(caller.Id, request.PreviousResponseId, context.RequestAborted);
            if (previousContext.Count == 0)
            {
                _logger.LogWarning("previous_response_id 热态缺失（过期或不存在），按仅本次 input 降级 prev={PrevId}", request.PreviousResponseId);
            }
        }

        List<ChatMessage> messages;
        try
        {
            var merged = previousContext.Count > 0 ? previousContext.Concat(inputItems).ToList() : inputItems;
            messages = MapMessages(request.Instructions, storedItems.Count > 0 ? storedItems.Concat(merged).ToList() : merged);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_input", "input 不是合法的消息内容.");
            return;
        }

        List<AITool> tools;
        ChatToolMode? toolMode;
        try
        {
            tools = MapTools(request);
            toolMode = SubsysGatewayToolChoice.Parse(request.ToolChoice, tools);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(context, 400, "invalid_request_error", "invalid_tools", "tools 不是合法的函数声明数组.");
            return;
        }

        // 最近使用时间节流刷新（60s 内不重复写）
        _ = TouchLastUsedAsync(caller.Id, context.RequestAborted);

        var innerClient = await _chatClientProvider.GetChatClientAsync(
            pair.Value.Model,
            pair.Value.Channel,
            context.RequestAborted,
            thinkingDisabled ? [new ThinkingDisabledRequestPolicy()] : null);
        var client = new SubsystemModelUsageChatClient(innerClient, _usageCounter, modelId, teamId, onBehalfOf, caller.Id);
        var options = new ChatOptions
        {
            Temperature = request.Temperature,
            TopP = request.TopP,
            MaxOutputTokens = request.MaxOutputTokens,
            Tools = tools.Count > 0 ? tools : null,
            ToolMode = toolMode,
            AllowMultipleToolCalls = request.ParallelToolCalls,
        };

        var responseId = $"resp_{Guid.CreateVersion7():N}";
        var messageId = $"msg_{Guid.CreateVersion7():N}";

        var conversationKey = string.IsNullOrWhiteSpace(conversationId)
            ? null
            : $"subsysgw:conv:{caller.Id:N}:{conversationId}";

        try
        {
            if (request.Stream)
            {
                var produced = await StreamAsync(context, client, messages, options, responseId, messageId, request.Model, context.RequestAborted);
                if (conversationKey != null)
                {
                    await SaveConversationAsync(conversationKey, storedItems, inputItems, produced.Text, produced.Calls, context.RequestAborted);
                }

                if (produced.Calls.Count > 0)
                {
                    // 仅含 function_call 的响应需要可被 previous_response_id 续引（工具循环窗口）；
                    // 纯文本响应不会被续引，不落热态
                    var chain = previousContext.Count > 0 ? previousContext.Concat(inputItems).ToList() : inputItems;
                    await SaveResponseContextAsync(caller.Id, responseId, chain, produced.Text, produced.Calls, context.RequestAborted);
                }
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

                var nonStreamOutput = new List<object> { BuildMessageItem(messageId, response.Text ?? string.Empty) };
                var callAdded = false;
                foreach (var message in response.Messages)
                {
                    foreach (var content in message.Contents)
                    {
                        // 并发降级串行：仅保留首个 function_call（其余由模型下一轮补发）
                        if (content is FunctionCallContent { CallId: not null and not "" } call && !callAdded)
                        {
                            callAdded = true;
                            nonStreamOutput.Add(new SubsysResponsesFunctionCallOutputItem
                            {
                                Id = $"fc_{Guid.CreateVersion7():N}",
                                CallId = call.CallId,
                                Name = call.Name,
                                Arguments = SerializeArguments(call.Arguments),
                            });
                        }
                    }
                }

                await WriteJsonAsync(context, 200, ToResponseObject(responseId, request.Model, nonStreamOutput, usage, status: "completed"));
                var nonStreamCalls = response.Messages.SelectMany(m => m.Contents.OfType<FunctionCallContent>())
                    .Where(c => !string.IsNullOrEmpty(c.CallId))
                    .Select(c => (CallId: c.CallId, Name: c.Name, Arguments: SerializeArguments(c.Arguments)))
                    .ToList();
                if (conversationKey != null)
                {
                    await SaveConversationAsync(conversationKey, storedItems, inputItems, response.Text ?? string.Empty, nonStreamCalls, context.RequestAborted);
                }

                if (nonStreamCalls.Count > 0)
                {
                    var chain = previousContext.Count > 0 ? previousContext.Concat(inputItems).ToList() : inputItems;
                    await SaveResponseContextAsync(caller.Id, responseId, chain, response.Text ?? string.Empty, nonStreamCalls, context.RequestAborted);
                }
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 客户端断开（SSE 取消属正常路径），连接已不可写
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 流中/流前失败都要让调用方可见：非标准 error 事件 OpenAI SDK 无类型映射（静默截断），
            // 因此同时补发标准 response.failed 事件；并记录根因（工具续跑上游失败排查主要依据）
            _logger.LogError(ex, "模型网关调用失败 model={ModelId} team={TeamId} hasStarted={HasStarted}", modelId, teamId, context.Response.HasStarted);
            try
            {
                foreach (var message in messages)
                {
                    var parts = string.Join("+", message.Contents.Select(c => c.GetType().Name.Replace("Content", string.Empty)));
                    var preview = message.Text is { Length: > 0 } t ? t.Length > 80 ? t[..80] : t : string.Empty;
                    _logger.LogError("失败请求消息 role={Role} parts={Parts} text={Text}", message.Role.Value, parts, preview);
                }
            }
            catch (Exception logEx)
            {
                _logger.LogWarning(logEx, "失败请求消息取证失败");
            }
            if (context.Response.HasStarted)
            {
                await WriteSseEventAsync(context, "error", new { type = "error", code = "provider_unavailable", message = "模型渠道调用失败." }, CancellationToken.None);
                var failed = ToResponseObject(responseId, request.Model, [BuildMessageItem(messageId, string.Empty)], null, status: "failed");
                await WriteSseEventAsync(context, "response.failed", new { type = "response.failed", response = failed }, CancellationToken.None);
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
    /// input 归一为原始项列表：字符串 → 单条 user message 项；数组 → 逐项克隆.
    /// </summary>
    private static List<JsonElement> GetInputItems(SubsysResponsesRequest request)
    {
        if (request.Input.ValueKind == JsonValueKind.String)
        {
            var text = request.Input.GetString() ?? string.Empty;
            var item = JsonSerializer.SerializeToElement(new
            {
                type = "message",
                role = "user",
                content = new[] { new { type = "input_text", text } },
            }, RequestJsonOptions);
            return [item];
        }

        if (request.Input.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("input must be a string or an array");
        }

        var items = new List<JsonElement>();
        foreach (var element in request.Input.EnumerateArray())
        {
            items.Add(element.Clone());
        }

        return items;
    }

    /// <summary>
    /// Responses 协议原始项 → ChatMessage 列表：instructions 映射 system；
    /// 支持 message 项 + 工具循环历史项 function_call/function_call_output（模型需看见上一轮调用与结果才能续推）.
    /// </summary>
    private static List<ChatMessage> MapMessages(string? instructions, IReadOnlyList<JsonElement> items)
    {
        var messages = new List<ChatMessage>();
        if (!string.IsNullOrWhiteSpace(instructions))
        {
            messages.Add(new ChatMessage(ChatRole.System, instructions));
        }

        foreach (var item in items)
        {
            var type = item.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
            switch (type)
            {
                case "message":
                {
                    var role = item.TryGetProperty("role", out var roleElement) ? roleElement.GetString() : "user";
                    var chatRole = role switch
                    {
                        "system" or "developer" => ChatRole.System,
                        "assistant" => ChatRole.Assistant,
                        _ => ChatRole.User,
                    };

                    var text = ExtractText(item.TryGetProperty("content", out var contentElement) ? contentElement : default);
                    messages.Add(new ChatMessage(chatRole, text));
                    break;
                }

                case "function_call":
                {
                    var callId = GetString(item, "call_id") ?? GetString(item, "id");
                    var name = GetString(item, "name");
                    if (string.IsNullOrWhiteSpace(callId) || string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    var arguments = ParseArguments(GetString(item, "arguments"));
                    messages.Add(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(callId, name, arguments)]));
                    break;
                }

                case "function_call_output":
                {
                    var callId = GetString(item, "call_id");
                    if (string.IsNullOrWhiteSpace(callId))
                    {
                        continue;
                    }

                    var output = GetString(item, "output") ?? string.Empty;
                    messages.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(callId, output)]));
                    break;
                }

                default:
                    // reasoning 等其余项与模型直调无关，忽略
                    continue;
            }
        }

        return messages;
    }

    /// <summary>
    /// Responses tools 声明 → 声明式工具列表（AIFunctionDeclaration 只描述不执行）：仅透传 name/description/参数 schema.
    /// </summary>
    private static List<AITool> MapTools(SubsysResponsesRequest request)
    {
        var tools = new List<AITool>();
        if (request.Tools is not { ValueKind: JsonValueKind.Array } toolsElement)
        {
            return tools;
        }

        foreach (var tool in toolsElement.EnumerateArray())
        {
            var name = GetString(tool, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var description = GetString(tool, "description");
            var parameters = tool.TryGetProperty("parameters", out var parametersElement) ? parametersElement : default;
            tools.Add(new SubsysGatewayToolFunction(name, description, parameters));
        }

        return tools;
    }

    /// <summary>
    /// 读取 JSON 对象的字符串属性（缺失或非字符串返回 null）.
    /// </summary>
    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    /// <summary>
    /// 工具参数 JSON 字符串 → 参数字典（FunctionCallContent 承载；非对象/空 → null）.
    /// </summary>
    private static IDictionary<string, object?>? ParseArguments(string? argumentsJson)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            IDictionary<string, object?> arguments = new Dictionary<string, object?>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                arguments[property.Name] = property.Value.Clone();
            }

            return arguments;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// FunctionCallContent 参数字典 → JSON 字符串（键保持模型侧原样，不加命名策略）.
    /// </summary>
    private static string SerializeArguments(IDictionary<string, object?>? arguments)
    {
        if (arguments == null || arguments.Count == 0)
        {
            return string.Empty;
        }

        return JsonSerializer.Serialize(arguments);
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
    /// SSE 流式响应：response.created → output_item.added → content_part.added → output_text.delta* →
    /// （function_call 项：output_item.added → function_call_arguments.delta* → arguments.done → output_item.done）→
    /// done 系列 → response.completed（output 含 message 与 function_call 项）.
    /// </summary>
    /// <summary>流式产出（文本 + 函数调用），供会话模式回写热态.</summary>
    private sealed record StreamProduced(string Text, List<(string CallId, string Name, string Arguments)> Calls);

    private async Task<StreamProduced> StreamAsync(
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

        var inProgress = ToResponseObject(responseId, model, [BuildMessageItem(messageId, string.Empty)], null, status: "in_progress");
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

        // 流完整性检测：正常完成的流必带 finish（ChatCompletions finish_reason / Anthropic stop_reason /
        // Gemini finishReason，渠道 IChatClient 适配层统一映射到 update.FinishReason）。上游中途断流时
        // SDK 对 EOF 静默完成（无 finish、无异常），若照常包装 response.completed，调用方会把截断当正常
        // 结束（静默截断）——此处无 finish 即转失败收口（error + response.failed + LogError 取证）。
        var sawFinishReason = false;

        // 模型发起的函数调用（按 call_id 累积参数，网关只透传不执行）。
        // 并发工具调用降级为串行：单次响应只透传首个 function_call（调用方编排器执行/回传后，
        // 模型在下一轮自然补发其余调用）——避免「服务端工具 + 前端透传工具」混合并行导致
        // 调用方编排器相互等待的死锁（工具路由契约：fe_ 前缀工具由前端执行）。
        var pendingCalls = new Dictionary<string, SubsysGatewayFunctionCallAccumulator>();
        var outputIndex = 1;
        var functionCallEmitted = false;

        await foreach (var update in client.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            if (update.FinishReason != null)
            {
                sawFinishReason = true;
            }

            if (update.Contents is not null)
            {
                foreach (var content in update.Contents)
                {
                    if (content is UsageContent usage)
                    {
                        if (usage.Details?.InputTokenCount is long input)
                        {
                            promptTokens = input;
                        }

                        if (usage.Details?.OutputTokenCount is long outputTokens)
                        {
                            completionTokens = outputTokens;
                        }

                        if (usage.Details?.CachedInputTokenCount is long cached)
                        {
                            cachedTokens = cached;
                        }
                    }
                    else if (content is FunctionCallContent { CallId: not null and not "" } call)
                    {
                        if (functionCallEmitted)
                        {
                            continue;
                        }

                        functionCallEmitted = true;
                        if (!pendingCalls.TryGetValue(call.CallId, out var accumulator))
                        {
                            accumulator = new SubsysGatewayFunctionCallAccumulator(call.CallId, $"fc_{Guid.CreateVersion7():N}", call.Name, outputIndex++);
                            pendingCalls[call.CallId] = accumulator;
                            await WriteSseEventAsync(context, "response.output_item.added", new
                            {
                                type = "response.output_item.added",
                                output_index = accumulator.OutputIndex,
                                item = new { id = accumulator.ItemId, type = "function_call", status = "in_progress", call_id = call.CallId, name = accumulator.Name, arguments = string.Empty },
                            }, cancellationToken);
                        }

                        var args = SerializeArguments(call.Arguments);
                        if (args.Length > accumulator.Arguments.Length)
                        {
                            var argsDelta = args[accumulator.Arguments.Length..];
                            accumulator.Arguments = args;
                            await WriteSseEventAsync(context, "response.function_call_arguments.delta", new
                            {
                                type = "response.function_call_arguments.delta",
                                item_id = accumulator.ItemId,
                                output_index = accumulator.OutputIndex,
                                delta = argsDelta,
                            }, cancellationToken);
                        }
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

        if (!sawFinishReason)
        {
            // 上游流未给 finish 即结束（渠道 SDK 对 EOF 静默完成）：转失败收口，
            // 异常由 InvokeAsync 统一捕获取证并补发 error + response.failed（调用方可见，不再静默截断）
            throw new MoAI.Infra.Exceptions.BusinessException("模型渠道流式响应中断（未收到 finish 即断流，疑似上游掐流）.") { StatusCode = 502 };
        }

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

        var callItems = new List<object>();
        foreach (var accumulator in pendingCalls.Values)
        {
            await WriteSseEventAsync(context, "response.function_call_arguments.done", new
            {
                type = "response.function_call_arguments.done",
                item_id = accumulator.ItemId,
                output_index = accumulator.OutputIndex,
                arguments = accumulator.Arguments,
            }, cancellationToken);
            var item = new SubsysResponsesFunctionCallOutputItem
            {
                Id = accumulator.ItemId,
                CallId = accumulator.CallId,
                Name = accumulator.Name,
                Arguments = accumulator.Arguments,
            };
            callItems.Add(item);
            await WriteSseEventAsync(context, "response.output_item.done", new
            {
                type = "response.output_item.done",
                output_index = accumulator.OutputIndex,
                item,
            }, cancellationToken);
        }

        var responseOutput = new List<object> { BuildMessageItem(messageId, text) };
        responseOutput.AddRange(callItems);
        var completed = ToResponseObject(responseId, model, responseOutput, promptTokens + completionTokens > 0 ? BuildUsage(promptTokens, completionTokens, cachedTokens) : null, status: "completed");
        await WriteSseEventAsync(context, "response.completed", new { type = "response.completed", response = completed }, cancellationToken);

        var producedCalls = pendingCalls.Values
            .Select(a => (CallId: a.CallId, Name: a.Name, Arguments: a.Arguments))
            .ToList();
        return new StreamProduced(text, producedCalls);
    }

    /// <summary>
    /// function_call 流式累积器：同一 call_id 的参数增量聚合为完整参数串.
    /// </summary>
    private sealed class SubsysGatewayFunctionCallAccumulator(string callId, string itemId, string name, int outputIndex)
    {
        /// <summary>call_id（模型侧工具调用标识）.</summary>
        public string CallId { get; } = callId;

        /// <summary>输出项 id（fc_ 前缀）.</summary>
        public string ItemId { get; } = itemId;

        /// <summary>工具名称.</summary>
        public string Name { get; } = name;

        /// <summary>输出项序号（message 项占 0，函数调用从 1 起）.</summary>
        public int OutputIndex { get; } = outputIndex;

        /// <summary>已累积参数 JSON 串.</summary>
        public string Arguments { get; set; } = string.Empty;
    }

    /// <summary>响应链热态 TTL（工具循环窗口）.</summary>
    private static readonly TimeSpan ResponseContextTtl = TimeSpan.FromMinutes(10);

    /// <summary>
    /// 装载响应链热态（previous_response_id 的累积上下文；缺失/损坏回退空列表）.
    /// </summary>
    private async Task<List<JsonElement>> LoadResponseContextAsync(Guid accessAppId, string responseId, CancellationToken cancellationToken)
    {
        var key = $"subsysgw:resp:{accessAppId:N}:{responseId}";
        try
        {
            var raw = await _redisDatabase.Database.StringGetAsync(key);
            if (raw.IsNullOrEmpty)
            {
                return [];
            }

            using var document = JsonDocument.Parse(raw.ToString());
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return document.RootElement.EnumerateArray().Select(x => x.Clone()).ToList();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "响应链热态损坏，按空重建 resp={ResponseId}", responseId);
            return [];
        }
    }

    /// <summary>
    /// 回写响应链热态：前链 ++ 本轮 input ++ 模型输出（供 previous_response_id 续引）；滑动 TTL，零落库.
    /// </summary>
    private async Task SaveResponseContextAsync(
        Guid accessAppId,
        string responseId,
        List<JsonElement> chainItems,
        string text,
        List<(string CallId, string Name, string Arguments)> calls,
        CancellationToken cancellationToken)
    {
        try
        {
            var items = new List<JsonElement>(chainItems.Count + calls.Count + 1);
            items.AddRange(chainItems);
            if (!string.IsNullOrEmpty(text))
            {
                items.Add(JsonSerializer.SerializeToElement(new
                {
                    type = "message",
                    role = "assistant",
                    content = new[] { new { type = "output_text", text } },
                }, RequestJsonOptions));
            }

            foreach (var call in calls)
            {
                items.Add(JsonSerializer.SerializeToElement(new
                {
                    type = "function_call",
                    call_id = call.CallId,
                    name = call.Name,
                    arguments = call.Arguments,
                }, RequestJsonOptions));
            }

            if (items.Count > ConversationMaxItems)
            {
                items = items.Skip(items.Count - ConversationMaxItems).ToList();
            }

            var key = $"subsysgw:resp:{accessAppId:N}:{responseId}";
            var json = JsonSerializer.Serialize(items, ResponseJsonOptions);
            await _redisDatabase.Database.StringSetAsync(key, json, ResponseContextTtl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "响应链热态回写失败 resp={ResponseId}", responseId);
        }
    }

    /// <summary>
    /// 装载会话热态历史（Redis；缺失/损坏回退空列表，会话从当前 input 重建）.
    /// </summary>
    private async Task<List<JsonElement>> LoadConversationAsync(Guid accessAppId, string conversationId, CancellationToken cancellationToken)
    {
        var key = $"subsysgw:conv:{accessAppId:N}:{conversationId}";
        try
        {
            var raw = await _redisDatabase.Database.StringGetAsync(key);
            if (raw.IsNullOrEmpty)
            {
                return [];
            }

            using var document = JsonDocument.Parse(raw.ToString());
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return document.RootElement.EnumerateArray().Select(x => x.Clone()).ToList();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "会话热态损坏，按空会话重建 conv={ConversationId}", conversationId);
            return [];
        }
    }

    /// <summary>
    /// 回写会话热态：存量 ++ 本轮增量 input ++ 模型输出项（assistant 文本/function_call），
    /// 滑动 TTL 刷新；超出条目上限丢弃最旧。零落库.
    /// </summary>
    private async Task SaveConversationAsync(
        string key,
        List<JsonElement> storedItems,
        List<JsonElement> inputItems,
        string text,
        List<(string CallId, string Name, string Arguments)> calls,
        CancellationToken cancellationToken)
    {
        try
        {
            var items = new List<JsonElement>(storedItems.Count + inputItems.Count + calls.Count + 1);
            items.AddRange(storedItems);
            items.AddRange(inputItems);
            if (!string.IsNullOrEmpty(text))
            {
                items.Add(JsonSerializer.SerializeToElement(new
                {
                    type = "message",
                    role = "assistant",
                    content = new[] { new { type = "output_text", text } },
                }, RequestJsonOptions));
            }

            foreach (var call in calls)
            {
                items.Add(JsonSerializer.SerializeToElement(new
                {
                    type = "function_call",
                    call_id = call.CallId,
                    name = call.Name,
                    arguments = call.Arguments,
                }, RequestJsonOptions));
            }

            if (items.Count > ConversationMaxItems)
            {
                items = items.Skip(items.Count - ConversationMaxItems).ToList();
            }

            var json = JsonSerializer.Serialize(items, ResponseJsonOptions);
            await _redisDatabase.Database.StringSetAsync(key, json, ConversationTtl);
        }
        catch (Exception ex)
        {
            // 热态写失败不影响本轮响应（会话退化为无状态，下轮全量重建）
            _logger.LogWarning(ex, "会话热态回写失败 key={Key}", key);
        }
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

    private static SubsysResponsesResponse ToResponseObject(string responseId, string model, List<object> output, SubsysResponsesUsage? usage, string status)
    {
        return new SubsysResponsesResponse
        {
            Id = responseId,
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Status = status,
            Model = model,
            Output = output,
            Usage = usage,
        };
    }

    private static SubsysResponsesOutputItem BuildMessageItem(string messageId, string text)
    {
        return new SubsysResponsesOutputItem
        {
            Id = messageId,
            Content = [new SubsysResponsesContentPart { Text = text }],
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

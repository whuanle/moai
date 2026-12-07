using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// OpenAI Responses API 兼容请求体（/api/subsys/ai/v1/responses）：
/// 实现模型直调所需字段子集（input/instructions/采样参数/stream + tools 函数声明透传），
/// 会话续接（previous_response_id/store）不在网关能力范围内——网关只提供模型与工具声明面，
/// 工具执行/agent 编排由子系统自建.
/// </summary>
public sealed class SubsysResponsesRequest
{
    /// <summary>模型 id（MoAI 模型 Guid 字符串，目录来自 /api/subsys/system/models/list）.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// 输入内容：字符串（单条 user 消息）或消息数组（OpenAI Responses 消息项，含 function_call/function_call_output 历史项），
    /// 每次请求自包含全量上下文（网关无会话、不落库）.
    /// </summary>
    public JsonElement Input { get; set; }

    /// <summary>
    /// 工具声明（Responses 扁平格式数组 <c>[{type:"function", name, description, parameters}]</c>，可选）：
    /// 网关只声明给模型不执行——模型发起 function_call 后由网关原样回传，调用方执行后再以全量 input 续问.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Tools { get; set; }

    /// <summary>工具选择约束：auto/none/required 或指定函数；必须透传，不能静默降为 auto.</summary>
    public JsonElement? ToolChoice { get; set; }

    /// <summary>是否允许同一响应并行调用多个工具.</summary>
    public bool? ParallelToolCalls { get; set; }

    /// <summary>
    /// 上一响应 id（可选，v3）：OpenAI SDK 工具续跑语义——携带时 input 为增量，
    /// 网关从 Redis 热态加载该响应的累积上下文合并后发上游（本响应的累积上下文亦存回，供下一轮引用）；
    /// 热态 TTL 10 分钟（工具循环窗口）、零落库；缺失/过期时降级为仅本次 input（记录告警）.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PreviousResponseId { get; set; }

    /// <summary>系统提示词（映射为 system 消息，可选）.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Instructions { get; set; }

    /// <summary>是否 SSE 流式（true=event 流，false=完整 JSON 响应）.</summary>
    public bool Stream { get; set; }

    /// <summary>采样温度（可选）.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? Temperature { get; set; }

    /// <summary>核采样（可选）.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? TopP { get; set; }

    /// <summary>最大输出 token 数（可选）.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxOutputTokens { get; set; }
}

/// <summary>
/// Responses 协议消息项（input 数组元素）：仅处理 type=message 项.
/// </summary>
public sealed class SubsysResponsesInputItem
{
    /// <summary>项类型：message.</summary>
    public string Type { get; set; } = "message";

    /// <summary>角色：system/developer/user/assistant.</summary>
    public string Role { get; set; } = "user";

    /// <summary>内容：字符串或内容数组（input_text/output_text/refusal 等按文本聚合）.</summary>
    public JsonElement Content { get; set; }
}

/// <summary>
/// Responses 协议响应对象（非流式整体返回 / 流式 response.completed 载荷）.
/// </summary>
public sealed class SubsysResponsesResponse
{
    /// <summary>响应 id（resp_ 前缀）.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>对象类型，固定 "response".</summary>
    public string Object { get; set; } = "response";

    /// <summary>创建时间（Unix 秒）.</summary>
    public long CreatedAt { get; set; }

    /// <summary>状态：completed / failed.</summary>
    public string Status { get; set; } = "completed";

    /// <summary>模型 id.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>输出项（assistant message + 模型发起的 function_call 项；元素为 SubsysResponsesOutputItem 或 SubsysResponsesFunctionCallOutputItem）.</summary>
    public List<object> Output { get; set; } = [];

    /// <summary>token 用量.</summary>
    public SubsysResponsesUsage? Usage { get; set; }

    /// <summary>错误信息（status=failed 时填充）.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SubsysResponsesError? Error { get; set; }
}

/// <summary>
/// Responses 协议输出项（assistant 消息）.
/// </summary>
public sealed class SubsysResponsesOutputItem
{
    /// <summary>项 id（msg_ 前缀）.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>项类型，固定 "message".</summary>
    public string Type { get; set; } = "message";

    /// <summary>状态，固定 "completed".</summary>
    public string Status { get; set; } = "completed";

    /// <summary>角色，固定 "assistant".</summary>
    public string Role { get; set; } = "assistant";

    /// <summary>内容（一条 output_text）.</summary>
    public List<SubsysResponsesContentPart> Content { get; set; } = [];
}

/// <summary>
/// Responses 协议内容项（output_text）.
/// </summary>
public sealed class SubsysResponsesContentPart
{
    /// <summary>内容类型，固定 "output_text".</summary>
    public string Type { get; set; } = "output_text";

    /// <summary>文本内容.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>注解（网关恒为空数组）.</summary>
    public List<object> Annotations { get; set; } = [];
}

/// <summary>
/// Responses 协议输出项（模型发起的 function_call，网关原样回传不执行）：
/// 调用方执行后把结果作为 input 的 function_call_output 项回传续问.
/// </summary>
public sealed class SubsysResponsesFunctionCallOutputItem
{
    /// <summary>项 id（fc_ 前缀）.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>项类型，固定 "function_call".</summary>
    public string Type { get; set; } = "function_call";

    /// <summary>状态，固定 "completed".</summary>
    public string Status { get; set; } = "completed";

    /// <summary>调用 id（与请求侧声明及 function_call_output.call_id 对应）.</summary>
    public string CallId { get; set; } = string.Empty;

    /// <summary>工具名称.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>工具参数（JSON 字符串）.</summary>
    public string Arguments { get; set; } = string.Empty;
}

/// <summary>
/// Responses 协议 token 用量.
/// </summary>
public sealed class SubsysResponsesUsage
{
    /// <summary>输入 token 数.</summary>
    public int InputTokens { get; set; }

    /// <summary>输入 token 明细.</summary>
    public SubsysResponsesUsageInputDetails? InputTokensDetails { get; set; }

    /// <summary>输出 token 数.</summary>
    public int OutputTokens { get; set; }

    /// <summary>总 token 数.</summary>
    public int TotalTokens { get; set; }
}

/// <summary>
/// 输入 token 明细.
/// </summary>
public sealed class SubsysResponsesUsageInputDetails
{
    /// <summary>缓存命中 token 数.</summary>
    public int CachedTokens { get; set; }
}

/// <summary>
/// Responses 协议错误对象.
/// </summary>
public sealed class SubsysResponsesError
{
    /// <summary>错误码.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>错误信息.</summary>
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// OpenAI 风格错误响应体（{"error":{...}}），网关所有 4xx/5xx 统一用它.
/// </summary>
public sealed class SubsysOpenAiErrorEnvelope
{
    /// <summary>错误对象.</summary>
    public SubsysResponsesError Error { get; set; } = new();
}

using System;

namespace MoAI.AIChannel.Queries.Responses;

/// <summary>
/// 系统协作面模型项（可用模型 = 模型与渠道均启用）.
/// </summary>
public class SystemModelItem
{
    /// <summary>
    /// ai模型 id（uuid；对话透传 X-Moai-Model-Id 即此值）.
    /// </summary>
    public Guid AiModelId { get; set; }

    /// <summary>
    /// 模型名称.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 渠道模型标识（即 ai_model.model_id）.
    /// </summary>
    public string ModelId { get; set; } = string.Empty;

    /// <summary>
    /// 所属渠道名称.
    /// </summary>
    public string ChannelName { get; set; } = string.Empty;

    /// <summary>
    /// 渠道供应商标识.
    /// </summary>
    public string ProviderKey { get; set; } = string.Empty;

    /// <summary>
    /// 模型类型（conversation/embedding/image-generation 等），对话类场景按 conversation 筛选.
    /// </summary>
    public string ModelKind { get; set; } = string.Empty;

    /// <summary>
    /// 是否支持视觉（图片输入）.
    /// </summary>
    public bool SupportsVision { get; set; }

    /// <summary>
    /// 是否支持工具调用（function calling）.
    /// </summary>
    public bool SupportsToolCall { get; set; }

    /// <summary>
    /// 是否支持推理（reasoning）.
    /// </summary>
    public bool SupportsReasoning { get; set; }

    /// <summary>
    /// 是否来自团队自有渠道（false=系统渠道模型）.
    /// </summary>
    public bool IsTeamChannel { get; set; }
}

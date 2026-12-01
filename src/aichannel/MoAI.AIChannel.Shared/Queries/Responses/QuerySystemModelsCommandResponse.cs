using System.Collections.Generic;

namespace MoAI.AIChannel.Queries.Responses;

/// <summary>
/// 系统协作面可用模型列表响应.
/// </summary>
public class QuerySystemModelsCommandResponse
{
    /// <summary>
    /// 模型集合.
    /// </summary>
    public IReadOnlyList<SystemModelItem> Items { get; set; } = new List<SystemModelItem>();
}

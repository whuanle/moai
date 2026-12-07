using Mediator;
using MoAI.AIChannel.Queries.Responses;

namespace MoAI.AIChannel.Queries;

/// <summary>
/// 查询系统内可用 AI 模型（模型与渠道均启用），供子系统协作面取值；
/// 供接入子系统（如 BI）拉取平台模型目录做功能级模型选择。
/// teamId=0（缺省）返回全量目录；teamId>0 按「团队可用」口径过滤
/// （团队自有渠道 ∪ 公开模型 ∪ 授权模型，与 AiModelResolver.ResolveByIdAsync 解析口径一致）.
/// </summary>
public class QuerySystemModelsCommand : IRequest<QuerySystemModelsCommandResponse>
{
    /// <summary>
    /// 团队 id 过滤（0 = 不过滤，返回全量目录）.
    /// </summary>
    public int TeamId { get; set; }
}

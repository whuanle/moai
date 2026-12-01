using Mediator;
using MoAI.AIChannel.Queries.Responses;

namespace MoAI.AIChannel.Queries;

/// <summary>
/// 查询系统内全部可用 AI 模型（模型与渠道均启用，含系统与团队渠道），供子系统协作面取值；
/// 供接入子系统（如 BI）拉取平台模型目录做功能级模型选择.
/// </summary>
public class QuerySystemModelsCommand : IRequest<QuerySystemModelsCommandResponse>
{
}

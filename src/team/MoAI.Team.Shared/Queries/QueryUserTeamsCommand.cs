using Mediator;
using MoAI.Team.Queries.Responses;

namespace MoAI.Team.Queries;

/// <summary>
/// 查询指定用户所属的团队（团队信息 + 成员角色/加入时间），供子系统协作面按用户直查使用.
/// </summary>
public class QueryUserTeamsCommand : IRequest<QueryUserTeamsCommandResponse>
{
    /// <summary>
    /// 用户 id.
    /// </summary>
    public long UserId { get; init; }
}

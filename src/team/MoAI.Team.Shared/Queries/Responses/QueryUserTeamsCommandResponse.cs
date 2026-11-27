namespace MoAI.Team.Queries.Responses;

/// <summary>
/// 按用户查询所属团队响应.
/// </summary>
public class QueryUserTeamsCommandResponse
{
    /// <summary>
    /// 团队集合（按团队 id 排序）.
    /// </summary>
    public IReadOnlyList<QueryUserTeamsCommandResponseItem> Items { get; set; } = new List<QueryUserTeamsCommandResponseItem>();
}

namespace MoAI.Team.Queries.Responses;

/// <summary>
/// 用户所属团队项（团队信息 + 该用户在此团队中的成员身份）.
/// </summary>
public class QueryUserTeamsCommandResponseItem
{
    /// <summary>
    /// 团队 id.
    /// </summary>
    public long TeamId { get; set; }

    /// <summary>
    /// 团队名称.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// 团队简介.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 是否禁用.
    /// </summary>
    public bool IsDisable { get; set; }

    /// <summary>
    /// 成员数量.
    /// </summary>
    public int MemberCount { get; set; }

    /// <summary>
    /// 团队头像公开访问地址（空=未设置）.
    /// </summary>
    public string Avatar { get; set; } = string.Empty;

    /// <summary>
    /// 该用户的成员角色（TeamRole 枚举值：0=Member，1=Admin，2=Owner）.
    /// </summary>
    public int Role { get; set; }

    /// <summary>
    /// 加入时间.
    /// </summary>
    public DateTimeOffset JoinTime { get; set; }
}

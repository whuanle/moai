using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Storage.Services;
using MoAI.Team.Queries;
using MoAI.Team.Queries.Responses;

namespace MoAI.Team.Handlers;

/// <summary>
/// <inheritdoc cref="QueryUserTeamsCommand"/>
/// </summary>
public class QueryUserTeamsCommandHandler : IRequestHandler<QueryUserTeamsCommand, QueryUserTeamsCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly IStorageService _storageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryUserTeamsCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="storageService">存储领域服务.</param>
    public QueryUserTeamsCommandHandler(DatabaseContext databaseContext, IStorageService storageService)
    {
        _databaseContext = databaseContext;
        _storageService = storageService;
    }

    /// <inheritdoc/>
    public async ValueTask<QueryUserTeamsCommandResponse> Handle(QueryUserTeamsCommand request, CancellationToken cancellationToken)
    {
        // 一次联查取齐团队信息与该用户的成员身份（角色/加入时间）
        var memberships = await _databaseContext.TeamUsers
            .Where(x => x.UserId == request.UserId)
            .Join(_databaseContext.Teams, tu => tu.TeamId, t => t.Id, (tu, t) => new { Team = t, tu.Role, tu.CreateTime })
            .OrderBy(x => x.Team.Id)
            .Select(x => new
            {
                x.Team.Id,
                x.Team.Name,
                x.Team.Description,
                x.Team.IsDisable,
                x.Team.AvatarPath,
                x.Role,
                x.CreateTime
            })
            .ToListAsync(cancellationToken);

        var teamIds = memberships.Select(x => x.Id).ToList();
        var counts = await _databaseContext.TeamUsers
            .Where(x => teamIds.Contains(x.TeamId))
            .GroupBy(x => x.TeamId)
            .Select(g => new { TeamId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TeamId, x => x.Count, cancellationToken);

        return new QueryUserTeamsCommandResponse
        {
            Items = memberships.Select(x => new QueryUserTeamsCommandResponseItem
            {
                TeamId = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsDisable = x.IsDisable,
                MemberCount = counts.GetValueOrDefault(x.Id),
                Avatar = string.IsNullOrWhiteSpace(x.AvatarPath)
                    ? string.Empty
                    : _storageService.GetPublicFileUrl(x.AvatarPath).ToString(),
                Role = x.Role,
                JoinTime = x.CreateTime
            }).ToList()
        };
    }
}

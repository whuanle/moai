using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Enums;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Core.Services;
using MoAI.Subsystem.Queries;
using MoAI.Subsystem.Queries.Responses;
using MoAI.Team.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="QueryTeamSubsystemCapabilitiesCommand"/>
/// </summary>
public class QueryTeamSubsystemCapabilitiesCommandHandler : IRequestHandler<QueryTeamSubsystemCapabilitiesCommand, QueryTeamSubsystemCapabilitiesCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ITeamService _teamService;
    private readonly SubsystemCapabilityProbe _capabilityProbe;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryTeamSubsystemCapabilitiesCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="teamService">团队领域服务.</param>
    /// <param name="capabilityProbe">子系统能力探测代理.</param>
    public QueryTeamSubsystemCapabilitiesCommandHandler(DatabaseContext databaseContext, ITeamService teamService, SubsystemCapabilityProbe capabilityProbe)
    {
        _databaseContext = databaseContext;
        _teamService = teamService;
        _capabilityProbe = capabilityProbe;
    }

    /// <inheritdoc/>
    public async ValueTask<QueryTeamSubsystemCapabilitiesCommandResponse> Handle(QueryTeamSubsystemCapabilitiesCommand request, CancellationToken cancellationToken)
    {
        var myRole = await _teamService.GetMyRoleAsync(request.TeamId, request.ContextUserId, cancellationToken);
        if (myRole == null)
        {
            throw new BusinessException("团队不存在或你不是团队成员.") { StatusCode = 404 };
        }

        var subsystems = await GetAuthorizedSubsystemsAsync(request.TeamId, cancellationToken);
        var items = new List<QueryTeamSubsystemCapabilitiesCommandResponseItem>();
        foreach (var subsystem in subsystems)
        {
            var probe = await _capabilityProbe.ProbeAsync(subsystem.Id, subsystem.BaseUrl, cancellationToken);
            items.Add(new QueryTeamSubsystemCapabilitiesCommandResponseItem
            {
                SubsystemId = subsystem.Id,
                Key = subsystem.Key,
                Name = subsystem.Name,
                Description = subsystem.Description,
                Online = probe.Online,
                Error = probe.Error,
                CapabilityCount = probe.Catalog?.Capabilities.Count ?? 0,
                ToolCount = probe.Catalog?.Capabilities.Sum(x => x.Tools.Count) ?? 0,
            });
        }

        return new QueryTeamSubsystemCapabilitiesCommandResponse { Items = items };
    }

    /// <summary>
    /// 团队可用子系统（启用 + 团队范围门禁，与 <c>QueryTeamAvailableSubsystemsCommandHandler</c> 口径一致）.
    /// </summary>
    internal async Task<List<Database.Entities.AccessAppEntity>> GetAuthorizedSubsystemsAsync(int teamId, CancellationToken cancellationToken)
    {
        var subsystems = await _databaseContext.AccessApps
            .Where(x => x.Level == AccessAppLevel.System && x.AppType == AccessAppType.Subsystem && x.Status == AccessAppStatus.Enabled)
            .ToListAsync(cancellationToken);

        var authorizedSubsystemIds = await _databaseContext.SubsystemTeamAuths
            .Where(x => x.TeamId == teamId)
            .Select(x => x.SubsystemId)
            .ToListAsync(cancellationToken);

        return subsystems
            .Where(x => x.TeamScope == SubsystemTeamScope.AllTeams || authorizedSubsystemIds.Contains(x.Id))
            .OrderBy(x => x.CreateTime)
            .ToList();
    }
}

/// <summary>
/// <inheritdoc cref="QueryTeamSubsystemCapabilityCommand"/>
/// </summary>
public class QueryTeamSubsystemCapabilityCommandHandler : IRequestHandler<QueryTeamSubsystemCapabilityCommand, QueryTeamSubsystemCapabilityCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ITeamService _teamService;
    private readonly SubsystemCapabilityProbe _capabilityProbe;
    private readonly QueryTeamSubsystemCapabilitiesCommandHandler _listHandler;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryTeamSubsystemCapabilityCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="teamService">团队领域服务.</param>
    /// <param name="capabilityProbe">子系统能力探测代理.</param>
    /// <param name="listHandler">列表 Handler（复用团队授权过滤口径）.</param>
    public QueryTeamSubsystemCapabilityCommandHandler(
        DatabaseContext databaseContext,
        ITeamService teamService,
        SubsystemCapabilityProbe capabilityProbe,
        QueryTeamSubsystemCapabilitiesCommandHandler listHandler)
    {
        _databaseContext = databaseContext;
        _teamService = teamService;
        _capabilityProbe = capabilityProbe;
        _listHandler = listHandler;
    }

    /// <inheritdoc/>
    public async ValueTask<QueryTeamSubsystemCapabilityCommandResponse> Handle(QueryTeamSubsystemCapabilityCommand request, CancellationToken cancellationToken)
    {
        var myRole = await _teamService.GetMyRoleAsync(request.TeamId, request.ContextUserId, cancellationToken);
        if (myRole == null)
        {
            throw new BusinessException("团队不存在或你不是团队成员.") { StatusCode = 404 };
        }

        var subsystems = await _listHandler.GetAuthorizedSubsystemsAsync(request.TeamId, cancellationToken);
        var subsystem = subsystems.FirstOrDefault(x => x.Id == request.SubsystemId)
            ?? throw new BusinessException("子系统不在该团队的可用范围内.") { StatusCode = 404 };

        var probe = await _capabilityProbe.ProbeAsync(subsystem.Id, subsystem.BaseUrl, cancellationToken);
        return new QueryTeamSubsystemCapabilityCommandResponse
        {
            Online = probe.Online,
            Error = probe.Error,
            Catalog = probe.Catalog,
        };
    }
}

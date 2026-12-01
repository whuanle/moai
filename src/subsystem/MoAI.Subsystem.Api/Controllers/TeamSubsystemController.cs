using Mediator;
using Microsoft.AspNetCore.Mvc;
using MoAI.Infra.Services;
using MoAI.Subsystem.Queries;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Controllers;

/// <summary>
/// 团队侧子系统查询接口：查询当前团队可用的子系统列表（团队成员可查）.
/// </summary>
[ApiController]
[Route("/team/{teamId}/subsystem")]
public class TeamSubsystemController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUserContextProvider _userContextProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="TeamSubsystemController"/> class.
    /// </summary>
    /// <param name="mediator">MediatR 实例，用于发送命令/查询.</param>
    /// <param name="userContextProvider">用户上下文提供者.</param>
    public TeamSubsystemController(IMediator mediator, IUserContextProvider userContextProvider)
    {
        _mediator = mediator;
        _userContextProvider = userContextProvider;
    }

    /// <summary>
    /// 查询团队可用子系统列表（团队成员）.
    /// </summary>
    /// <param name="teamId">团队 id.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>返回 <see cref="QueryTeamAvailableSubsystemsCommandResponse"/>.</returns>
    [HttpGet("list")]
    public async Task<QueryTeamAvailableSubsystemsCommandResponse> List(int teamId, CancellationToken ct)
    {
        var command = new QueryTeamAvailableSubsystemsCommand { TeamId = teamId };
        _userContextProvider.SetUserContext(command);
        return await _mediator.Send(command, ct);
    }

    /// <summary>
    /// 查询团队可用子系统的能力概览（团队成员）：逐个探测开放面能力清单（探测带缓存）.
    /// </summary>
    /// <param name="teamId">团队 id.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>返回 <see cref="QueryTeamSubsystemCapabilitiesCommandResponse"/>.</returns>
    [HttpGet("capabilities")]
    public async Task<QueryTeamSubsystemCapabilitiesCommandResponse> Capabilities(int teamId, CancellationToken ct)
    {
        var command = new QueryTeamSubsystemCapabilitiesCommand { TeamId = teamId };
        _userContextProvider.SetUserContext(command);
        return await _mediator.Send(command, ct);
    }

    /// <summary>
    /// 查询单个团队可用子系统的能力清单（团队成员）：代理子系统开放面（探测带缓存）.
    /// </summary>
    /// <param name="teamId">团队 id.</param>
    /// <param name="subsystemId">子系统接入 id.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>返回 <see cref="QueryTeamSubsystemCapabilityCommandResponse"/>.</returns>
    [HttpGet("{subsystemId}/capabilities")]
    public async Task<QueryTeamSubsystemCapabilityCommandResponse> Capability(int teamId, Guid subsystemId, CancellationToken ct)
    {
        var command = new QueryTeamSubsystemCapabilityCommand { TeamId = teamId, SubsystemId = subsystemId };
        _userContextProvider.SetUserContext(command);
        return await _mediator.Send(command, ct);
    }
}

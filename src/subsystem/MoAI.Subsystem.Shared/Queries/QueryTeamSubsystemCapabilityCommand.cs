using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Subsystem.Models;
using MoAI.Infra.Models;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Queries;

/// <summary>
/// 查询单个团队可用子系统的能力清单（团队成员）：代理子系统开放面（带缓存）.
/// </summary>
public class QueryTeamSubsystemCapabilityCommand : IUserIdContext, IRequest<QueryTeamSubsystemCapabilityCommandResponse>, IModelValidator<QueryTeamSubsystemCapabilityCommand>
{
    /// <summary>团队 id.</summary>
    [JsonIgnore]
    public int TeamId { get; set; }

    /// <summary>子系统接入 id.</summary>
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <inheritdoc/>
    public long ContextUserId { get; init; }

    /// <inheritdoc/>
    public UserType ContextUserType { get; init; }

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<QueryTeamSubsystemCapabilityCommand> validate)
    {
        validate.RuleFor(x => x.TeamId).GreaterThan(0).WithMessage("团队 id 不正确.");
        validate.RuleFor(x => x.SubsystemId).NotEmpty().WithMessage("子系统 id 不正确.");
    }
}

/// <summary>
/// 团队子系统能力清单查询结果.
/// </summary>
public class QueryTeamSubsystemCapabilityCommandResponse
{
    /// <summary>开放面是否在线（探测缓存）.</summary>
    public bool Online { get; init; }

    /// <summary>离线原因（在线为空）.</summary>
    public string? Error { get; init; }

    /// <summary>能力清单（在线时非空）.</summary>
    public SubsystemCapabilityCatalog? Catalog { get; init; }
}

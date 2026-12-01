using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Infra.Models;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Queries;

/// <summary>
/// 查询团队可用子系统的能力概览（团队成员）：授权子系统逐个探测开放面能力清单（带缓存）.
/// </summary>
public class QueryTeamSubsystemCapabilitiesCommand : IUserIdContext, IRequest<QueryTeamSubsystemCapabilitiesCommandResponse>, IModelValidator<QueryTeamSubsystemCapabilitiesCommand>
{
    /// <summary>团队 id.</summary>
    [JsonIgnore]
    public int TeamId { get; set; }

    /// <inheritdoc/>
    public long ContextUserId { get; init; }

    /// <inheritdoc/>
    public UserType ContextUserType { get; init; }

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<QueryTeamSubsystemCapabilitiesCommand> validate)
    {
        validate.RuleFor(x => x.TeamId).GreaterThan(0).WithMessage("团队 id 不正确.");
    }
}

/// <summary>
/// 团队子系统能力概览查询结果.
/// </summary>
public class QueryTeamSubsystemCapabilitiesCommandResponse
{
    /// <summary>子系统能力概览列表.</summary>
    public IReadOnlyList<QueryTeamSubsystemCapabilitiesCommandResponseItem> Items { get; init; } = [];
}

/// <summary>
/// 子系统能力概览项.
/// </summary>
public class QueryTeamSubsystemCapabilitiesCommandResponseItem
{
    /// <summary>子系统接入 id.</summary>
    public Guid SubsystemId { get; init; }

    /// <summary>接入 appid.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>子系统名称.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>子系统描述.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>开放面是否在线（探测缓存）.</summary>
    public bool Online { get; init; }

    /// <summary>离线原因（在线为空）.</summary>
    public string? Error { get; init; }

    /// <summary>能力数量.</summary>
    public int CapabilityCount { get; init; }

    /// <summary>工具总数.</summary>
    public int ToolCount { get; init; }
}

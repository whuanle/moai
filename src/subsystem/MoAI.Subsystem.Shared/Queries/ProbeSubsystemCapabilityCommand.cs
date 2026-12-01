using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Queries;

/// <summary>
/// 显式探测子系统能力开放面（管理端，root）：发起真实探测（带缓存），返回在线状态与能力/工具计数.
/// </summary>
public class ProbeSubsystemCapabilityCommand : IRequest<ProbeSubsystemCapabilityCommandResponse>, IModelValidator<ProbeSubsystemCapabilityCommand>
{
    /// <summary>子系统接入 id，由 Controller 从路由参数回填.</summary>
    [JsonIgnore]
    public Guid SubsysAppId { get; set; }

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<ProbeSubsystemCapabilityCommand> validate)
    {
        validate.RuleFor(x => x.SubsysAppId).NotEmpty().WithMessage("子系统 id 不正确.");
    }
}

using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Infra.Models;

namespace MoAI.Subsystem.Commands;

/// <summary>由所属接入撤销一个用户委托会话.</summary>
public class SubsystemSsoRevokeCommand : IRequest<EmptyCommandResponse>, IModelValidator<SubsystemSsoRevokeCommand>
{
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    public string RefreshToken { get; init; } = string.Empty;

    public static void Validate(AbstractValidator<SubsystemSsoRevokeCommand> validate)
        => validate.RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(16384);
}

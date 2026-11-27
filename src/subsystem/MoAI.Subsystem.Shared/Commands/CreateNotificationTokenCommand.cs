using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;

namespace MoAI.Subsystem.Commands;

/// <summary>使用机器凭据及有效 SSO 委托证明签发当前用户的短期通知凭据.</summary>
public class CreateNotificationTokenCommand : IRequest<CreateNotificationTokenResponse>, IModelValidator<CreateNotificationTokenCommand>
{
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <summary>SSO 用户委托 refresh，绝不下发至浏览器或记录日志.</summary>
    public string DelegationToken { get; init; } = string.Empty;

    public static void Validate(AbstractValidator<CreateNotificationTokenCommand> validate)
        => validate.RuleFor(x => x.DelegationToken).NotEmpty().MaximumLength(16384);
}

/// <summary>只能用于个人通知 Hub.</summary>
public class CreateNotificationTokenResponse
{
    public string Token { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; init; }
}

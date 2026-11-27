using Mediator;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>委托证明及实时准入均通过才签发通知 token.</summary>
public class CreateNotificationTokenCommandHandler(
    ISubsystemTokenProvider delegation,
    SubsysUserNotificationAccess access,
    SubsysNotificationTokenProvider tokens) : IRequestHandler<CreateNotificationTokenCommand, CreateNotificationTokenResponse>
{
    public async ValueTask<CreateNotificationTokenResponse> Handle(CreateNotificationTokenCommand request, CancellationToken cancellationToken)
    {
        if (!delegation.TryValidateUserRefreshToken(request.DelegationToken, out var appId, out var userId, out var version)
            || appId != request.SubsystemId
            || !await access.IsValidAsync(appId, userId, version, cancellationToken))
            throw new BusinessException("通知委托已失效，请重新登录.") { StatusCode = 403 };
        var issued = tokens.Issue(appId, userId, version);
        return new CreateNotificationTokenResponse { Token = issued.Token, ExpiresAt = issued.ExpiresAt };
    }
}

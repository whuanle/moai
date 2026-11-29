using Mediator;
using MoAI.Infra.Exceptions;
using MoAI.Infra.Models;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>撤销仅影响所属接入的原始会话，不变更用户全局版本.</summary>
public class SubsystemSsoRevokeCommandHandler(ISubsystemTokenProvider tokens, SubsystemUserSessions sessions)
    : IRequestHandler<SubsystemSsoRevokeCommand, EmptyCommandResponse>
{
    public async ValueTask<EmptyCommandResponse> Handle(SubsystemSsoRevokeCommand request, CancellationToken cancellationToken)
    {
        var principal = tokens.ValidateUserToken(request.RefreshToken, refresh: true);
        if (principal == null
            || !Guid.TryParse(principal.FindFirst(SubsystemAuthDefaults.ClaimSubsystemId)?.Value, out var appId)
            || appId != request.SubsystemId
            || !Guid.TryParseExact(principal.FindFirst(SubsystemAuthDefaults.ClaimSessionId)?.Value, "N", out var sid))
            throw new BusinessException("refresh token 无效或已过期.") { StatusCode = 401 };
        await sessions.RevokeAsync(appId, sid);
        return EmptyCommandResponse.Default;
    }
}

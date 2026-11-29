using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Core.Services;
using MoAI.Subsystem.Queries.Responses;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="SubsystemSsoRefreshCommand"/>
/// </summary>
public class SubsystemSsoRefreshCommandHandler : IRequestHandler<SubsystemSsoRefreshCommand, SubsystemSsoExchangeCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemTokenProvider _tokenProvider;
    private readonly SubsysUserNotificationAccess _access;
    private readonly SubsystemUserSessions _sessions;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemSsoRefreshCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="tokenProvider">子系统 token 服务.</param>
    public SubsystemSsoRefreshCommandHandler(DatabaseContext databaseContext, ISubsystemTokenProvider tokenProvider, SubsysUserNotificationAccess access, SubsystemUserSessions sessions)
    {
        _databaseContext = databaseContext;
        _tokenProvider = tokenProvider;
        _access = access;
        _sessions = sessions;
    }

    /// <inheritdoc/>
    public async ValueTask<SubsystemSsoExchangeCommandResponse> Handle(SubsystemSsoRefreshCommand request, CancellationToken cancellationToken)
    {
        if (!_tokenProvider.TryValidateUserRefreshToken(request.RefreshToken, out var subsystemId, out var userId, out var authVersion)
            || subsystemId != request.SubsystemId)
        {
            throw new BusinessException("refresh token 无效或已过期.") { StatusCode = 401 };
        }

        // 刷新时按数据库当前状态重验：用户被删/禁用立即失效；鉴权版本落后（强制下线/禁用/启用/改密）同样拒绝
        var user = await _databaseContext.Users
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user == null || user.IsDisable)
        {
            throw new BusinessException("用户不存在或已禁用.") { StatusCode = 403 };
        }

        if (authVersion != user.AuthVersion)
        {
            throw new BusinessException("登录状态已失效，请重新登录.") { StatusCode = 401 };
        }

        var principal = _tokenProvider.ValidateUserToken(request.RefreshToken, refresh: true);
        if (principal == null
            || !Guid.TryParseExact(principal.FindFirst(SubsystemAuthDefaults.ClaimSessionId)?.Value, "N", out var sessionId)
            || !await _sessions.IsActiveAsync(subsystemId, sessionId)
            || !await _access.IsValidAsync(subsystemId, userId, authVersion, cancellationToken))
            throw new BusinessException("登录状态已失效，请重新登录.") { StatusCode = 401 };

        var subsystem = await _databaseContext.AccessApps
            .Where(x => x.Level == MoAI.Database.Enums.AccessAppLevel.System)
            .FirstAsync(x => x.Id == request.SubsystemId, cancellationToken);
        return SubsystemSsoExchangeCommandHandler.BuildResponse(_tokenProvider.GenerateUserTokens(subsystem, user.Id, user.AuthVersion, sessionId), user);
    }
}

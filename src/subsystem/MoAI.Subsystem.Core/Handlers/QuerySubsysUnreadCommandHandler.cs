using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Queries;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary><inheritdoc cref="QuerySubsysUnreadCommand"/></summary>
public class QuerySubsysUnreadCommandHandler(DatabaseContext databaseContext, SubsysUserNotificationAccess access)
    : IRequestHandler<QuerySubsysUnreadCommand, SubsysUnreadResponse>
{
    /// <inheritdoc/>
    public async ValueTask<SubsysUnreadResponse> Handle(QuerySubsysUnreadCommand request, CancellationToken cancellationToken)
    {
        var allowed = await access.AllowedAsync(request.SubsystemId, [request.UserId], cancellationToken);
        if (!allowed.Contains(request.UserId))
            throw new BusinessException("无权订阅该用户通知.") { StatusCode = 403 };
        return new SubsysUnreadResponse
        {
            Count = await databaseContext.Messages.CountAsync(x => x.RecipientUserId == request.UserId && !x.IsRead, cancellationToken),
        };
    }
}

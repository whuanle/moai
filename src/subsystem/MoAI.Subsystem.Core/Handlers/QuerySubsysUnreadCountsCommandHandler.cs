using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Subsystem.Queries;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary><inheritdoc cref="QuerySubsysUnreadCountsCommand"/></summary>
public class QuerySubsysUnreadCountsCommandHandler(DatabaseContext databaseContext, SubsysUserNotificationAccess access)
    : IRequestHandler<QuerySubsysUnreadCountsCommand, SubsysUnreadCountsResponse>
{
    /// <inheritdoc/>
    public async ValueTask<SubsysUnreadCountsResponse> Handle(QuerySubsysUnreadCountsCommand request, CancellationToken cancellationToken)
    {
        var allowed = await access.AllowedAsync(request.SubsystemId, request.UserIds, cancellationToken);
        var counts = await databaseContext.Messages.Where(x => allowed.Contains(x.RecipientUserId) && !x.IsRead)
            .GroupBy(x => x.RecipientUserId).Select(x => new { UserId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);
        return new SubsysUnreadCountsResponse
        {
            Items = allowed.Select(id => new SubsysUnreadCountItem { UserId = id, Count = counts.GetValueOrDefault(id) }).ToArray(),
        };
    }
}

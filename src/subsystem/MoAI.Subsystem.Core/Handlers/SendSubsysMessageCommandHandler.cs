using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Enums;
using MoAI.Infra.Exceptions;
using MoAI.Message.Models;
using MoAI.Message.Services;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="SendSubsysMessageCommand"/>
/// </summary>
public class SendSubsysMessageCommandHandler(
    DatabaseContext databaseContext,
    SubsysMessageAudienceResolver resolver,
    SubsysMessageRateLimiter rateLimiter,
    IMessageService messageService) : IRequestHandler<SendSubsysMessageCommand, SendSubsysMessageResponse>
{
    /// <inheritdoc/>
    public async ValueTask<SendSubsysMessageResponse> Handle(SendSubsysMessageCommand request, CancellationToken cancellationToken)
    {
        var app = await databaseContext.AccessApps.AsNoTracking().FirstOrDefaultAsync(
            x => x.Id == request.SubsystemId && x.Level == AccessAppLevel.System && x.Status == AccessAppStatus.Enabled,
            cancellationToken);
        if (app == null)
        {
            throw new BusinessException("系统级接入不可用.") { StatusCode = 403 };
        }

        await rateLimiter.CheckAsync(app.Id);
        var recipients = await resolver.ResolveAsync(request.Include, request.Exclude, cancellationToken);
        if (recipients.Length > 0)
        {
            await messageService.SendToUsersAsync(new MessageSendItem
            {
                Title = request.Title,
                Content = request.Content,
                MessageType = request.MessageType,
                Source = $"subsystem:{app.Id:N}",
            }, recipients, cancellationToken);
        }

        return new SendSubsysMessageResponse { RecipientCount = recipients.Length };
    }
}

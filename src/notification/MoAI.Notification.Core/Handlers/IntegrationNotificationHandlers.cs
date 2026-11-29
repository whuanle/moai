using Mediator;
using MoAI.Notification.Commands;
using MoAI.Notification.Services;

namespace MoAI.Notification.Handlers;

public class SubmitIntegrationNotificationCommandHandler(IntegrationNotificationService service)
    : IRequestHandler<SubmitIntegrationNotificationCommand, IntegrationNotificationReceipt>
{
    public async ValueTask<IntegrationNotificationReceipt> Handle(SubmitIntegrationNotificationCommand request, CancellationToken ct)
        => await service.SubmitAsync(request, ct);
}

public class QueryIntegrationNotificationChannelsCommandHandler(IntegrationNotificationService service)
    : IRequestHandler<QueryIntegrationNotificationChannelsCommand, List<IntegrationNotificationChannel>>
{
    public async ValueTask<List<IntegrationNotificationChannel>> Handle(QueryIntegrationNotificationChannelsCommand request, CancellationToken ct)
        => await service.ChannelsAsync(request.IntegrationId, request.Management, ct);
}

public class SetIntegrationNotificationGrantsCommandHandler(IntegrationNotificationService service)
    : IRequestHandler<SetIntegrationNotificationGrantsCommand, bool>
{
    public async ValueTask<bool> Handle(SetIntegrationNotificationGrantsCommand request, CancellationToken ct)
        => await service.GrantAsync(request.IntegrationId, request.ChannelIds, ct);
}

public class QueryIntegrationNotificationReceiptCommandHandler(IntegrationNotificationService service)
    : IRequestHandler<QueryIntegrationNotificationReceiptCommand, IntegrationNotificationReceipt>
{
    public async ValueTask<IntegrationNotificationReceipt> Handle(QueryIntegrationNotificationReceiptCommand request, CancellationToken ct)
        => await service.ReceiptAsync(request.IntegrationId, request.Id, false, ct);
}

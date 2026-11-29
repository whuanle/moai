using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoAI.Notification.Commands;

namespace MoAI.Subsystem.Controllers;

/// <summary>显式授权的通知协作面；不返回渠道配置或密钥.</summary>
[ApiController]
[Route("/subsys/system/notification")]
public class SystemNotificationController(IMediator mediator) : ControllerBase
{
    [HttpGet("channels")]
    [AllowAnonymous]
    public async Task<List<IntegrationNotificationChannel>> Channels(CancellationToken ct)
        => await mediator.Send(new QueryIntegrationNotificationChannelsCommand { IntegrationId = SystemFaceGuard.RequireCaller(HttpContext).Id }, ct);

    [HttpPost("send")]
    [AllowAnonymous]
    [RequestSizeLimit(131072)]
    public async Task<IntegrationNotificationReceipt> Send([FromBody] SubmitIntegrationNotificationCommand command, CancellationToken ct)
    {
        command.IntegrationId = SystemFaceGuard.RequireCaller(HttpContext).Id;
        return await mediator.Send(command, ct);
    }

    [HttpGet("requests/{id:guid}")]
    [AllowAnonymous]
    public async Task<IntegrationNotificationReceipt> Receipt(Guid id, CancellationToken ct)
        => await mediator.Send(new QueryIntegrationNotificationReceiptCommand { IntegrationId = SystemFaceGuard.RequireCaller(HttpContext).Id, Id = id }, ct);
}

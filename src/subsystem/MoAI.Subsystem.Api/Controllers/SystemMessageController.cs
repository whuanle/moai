using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoAI.Subsystem.Commands;

namespace MoAI.Subsystem.Controllers;

/// <summary>
/// 系统级接入站内信协作面；机器鉴权由接入中间件承担.
/// </summary>
[Microsoft.AspNetCore.HttpLogging.HttpLogging(Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.None)]
[ApiController]
[Route("/subsys/system/messages")]
public class SystemMessageController(IMediator mediator) : ControllerBase
{
    /// <summary>以 SSO 用户委托证明换取浏览器个人通知凭据，不接受用户 id.</summary>
    [HttpPost("notification-token")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<CreateNotificationTokenResponse> NotificationToken([FromBody] CreateNotificationTokenCommand command, CancellationToken ct)
    {
        command.SubsystemId = SystemFaceGuard.RequireCaller(HttpContext).Id;
        return mediator.Send(command, ct).AsTask();
    }

    /// <summary>
    /// 查询具备本接入准入资格用户的未读数，不返回消息内容.
    /// </summary>
    [HttpGet("users/{userId:long}/unread-count")]
    [AllowAnonymous]
    public Task<MoAI.Subsystem.Queries.SubsysUnreadResponse> Unread(long userId, CancellationToken ct)
    {
        var caller = SystemFaceGuard.RequireCaller(HttpContext);
        return mediator.Send(new MoAI.Subsystem.Queries.QuerySubsysUnreadCommand
        {
            SubsystemId = caller.Id,
            UserId = userId,
        }, ct).AsTask();
    }

    /// <summary>批量查询获准用户未读数，禁止逐用户扇出.</summary>
    [HttpPost("unread-counts")]
    [AllowAnonymous]
    [RequestSizeLimit(131072)]
    public Task<MoAI.Subsystem.Queries.SubsysUnreadCountsResponse> UnreadCounts([FromBody] MoAI.Subsystem.Queries.QuerySubsysUnreadCountsCommand command, CancellationToken ct)
    {
        command.SubsystemId = SystemFaceGuard.RequireCaller(HttpContext).Id;
        return mediator.Send(command, ct).AsTask();
    }

    /// <summary>
    /// 发送站内信（包含并集减排除并集）；不保证重复请求幂等，调用方不得自动重试.
    /// </summary>
    /// <param name="command">消息与受众选择.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>实际收件人数.</returns>
    [HttpPost]
    [AllowAnonymous]
    [RequestSizeLimit(131072)]
    public Task<SendSubsysMessageResponse> Send([FromBody] SendSubsysMessageCommand command, CancellationToken ct)
    {
        command.SubsystemId = SystemFaceGuard.RequireCaller(HttpContext).Id;
        return mediator.Send(command, ct).AsTask();
    }
}

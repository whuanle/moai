using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoAI.AIChannel.Queries;
using MoAI.AIChannel.Queries.Responses;

namespace MoAI.Subsystem.Controllers;

/// <summary>
/// 系统资源协作面——AI 模型目录（/api/subsys/system/models/*）：
/// 鉴权由 SubsysAccessMiddleware 承担，资源范围分档已下线（任一系统级接入全量可用）；
/// 返回平台全部可用模型（模型与渠道均启用），供接入子系统做功能级模型选择.
/// </summary>
[ApiController]
[Route("/subsys/system/models")]
public class SystemModelController : ControllerBase
{
    private readonly IMediator _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemModelController"/> class.
    /// </summary>
    /// <param name="mediator">MediatR 实例.</param>
    public SystemModelController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// 查询平台可用模型列表（模型与渠道均启用；系统渠道排前，同名 model_id 去重保留系统渠道一条）.
    /// </summary>
    /// <param name="teamId">团队 id 过滤（可选；&gt;0 时按「团队可用」口径：团队自有渠道 ∪ 公开模型 ∪ 授权模型）.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>返回 <see cref="QuerySystemModelsCommandResponse"/>.</returns>
    [HttpGet("list")]
    [AllowAnonymous]
    public Task<QuerySystemModelsCommandResponse> List([FromQuery] int teamId = 0, CancellationToken ct = default)
    {
        SystemFaceGuard.RequireCaller(HttpContext);
        return _mediator.Send(new QuerySystemModelsCommand { TeamId = teamId }, ct).AsTask();
    }
}

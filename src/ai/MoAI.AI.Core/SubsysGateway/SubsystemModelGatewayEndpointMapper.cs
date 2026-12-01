using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MoAI.AI.SubsysGateway;

namespace MoAI.AI;

/// <summary>
/// 子系统模型网关端点映射（POST /api/subsys/ai/v1/responses，OpenAI Responses 兼容）：
/// 鉴权（mesh token + ai:invoke scope）由 SubsysAccessMiddleware 在管道中完成，
/// 端点本体以匿名元数据挂载（跳过内部 JWT/用户态拦截），调用方上下文由网关服务自行读取.
/// </summary>
public static class SubsystemModelGatewayEndpointMapper
{
    /// <summary>
    /// 映射子系统模型网关端点.
    /// </summary>
    /// <param name="endpoints">端点路由构建器.</param>
    /// <returns>返回原构建器.</returns>
    public static IEndpointRouteBuilder MapSubsystemModelGateway(this IEndpointRouteBuilder endpoints)
    {
        // /api/subsys/** 路径不走 MVC /api 前缀 convention，模板需写完整路径
        endpoints.MapPost("/api/subsys/ai/v1/responses", async (HttpContext context, SubsystemModelGatewayService service) =>
            await service.InvokeAsync(context))
            .AllowAnonymous();

        return endpoints;
    }
}

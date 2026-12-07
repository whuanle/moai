using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MoAI.AI;

/// <summary>
/// 子系统 AG-UI 模型面端点映射（POST /api/subsys/ai/v1/agui，AG-UI SSE）：
/// 供接入子系统以 AG-UI 协议调用平台模型（MAF 官方宿主承接协议，替代手写 Responses 翻译）。
/// 鉴权（mesh token + ai:invoke scope + 团队/模型/限流）在 SubsysAccessMiddleware 与
/// SubsystemAguiDispatcher 装配阶段完成；minimal API 不吃 /api 前缀 convention，模板写全路径.
/// </summary>
public static class SubsystemAguiEndpointMapper
{
    /// <summary>子系统 AG-UI 模型面 agent 名称（keyed 注册）.</summary>
    public const string AgentName = "moai-subsystem-model";

    /// <summary>
    /// 映射子系统 AG-UI 模型面端点.
    /// </summary>
    /// <param name="endpoints">端点路由构建器.</param>
    /// <returns>返回原构建器.</returns>
    public static IEndpointRouteBuilder MapSubsystemAguiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapAGUIServer(AgentName, "/api/subsys/ai/v1/agui");
        return endpoints;
    }
}

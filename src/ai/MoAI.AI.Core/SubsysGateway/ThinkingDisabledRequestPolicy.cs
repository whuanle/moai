using System;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// 思考关闭请求体改写策略（OpenAI 兼容渠道）：请求发出前向上游请求体注入思考关闭参数——
/// 覆盖主流参数族：GLM/智谱 <c>thinking.type=disabled</c>（GLM-4.5+/5 系唯一生效旋钮）、
/// Qwen/DashScope <c>enable_thinking=false</c>、通用 OpenAI 兼容 <c>reasoning_effort=none</c>。
/// GLM 5.3 使用 thinking=enabled + reasoning_effort=low；请求体非 JSON 对象或改写失败时原样放行。
/// 由子系统模型网关在 <see cref="HeaderName"/>=<see cref="HeaderValueDisabled"/> 时挂 PerCall 生效.
/// </summary>
public sealed class ThinkingDisabledRequestPolicy : PipelinePolicy
{
    /// <summary>思考开关请求头名（子系统网关入口，BI 侧由 SubsysGatewayHeaderPolicy 注入）.</summary>
    public const string HeaderName = "X-Moai-Thinking";

    /// <summary>思考关闭取值.</summary>
    public const string HeaderValueDisabled = "disabled";

    /// <inheritdoc/>
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Apply(message);
        ProcessNext(message, pipeline, currentIndex);
    }

    /// <inheritdoc/>
    public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Apply(message);
        return ProcessNextAsync(message, pipeline, currentIndex);
    }

    private static void Apply(PipelineMessage message)
    {
        var content = message.Request.Content;
        if (content == null)
        {
            return;
        }

        try
        {
            // BinaryContent 只暴露 WriteTo：落到内存流后再解码为 JSON 改写
            using var buffer = new System.IO.MemoryStream();
            content.WriteTo(buffer, default);
            var bodyText = Encoding.UTF8.GetString(buffer.ToArray());
            if (JsonNode.Parse(bodyText) is not JsonObject body)
            {
                return;
            }

            ApplyPreference(body);
            message.Request.Content = BinaryContent.Create(BinaryData.FromObjectAsJson(body));
        }
        catch
        {
            // 请求体改写失败不阻断调用（保留原请求体放行，思考开关降级为渠道默认）
        }
    }
    /// <summary>按上游模型应用快速模式；GLM 5.3 仅接受开启思考并降低推理强度.</summary>
    public static void ApplyPreference(JsonObject body)
    {
        var model = body["model"]?.GetValue<string>() ?? string.Empty;
        if (model.Contains("glm-5.3", StringComparison.OrdinalIgnoreCase))
        {
            body["thinking"] = new JsonObject { ["type"] = "enabled" };
            body["reasoning_effort"] = "low";
            body.Remove("enable_thinking");
            return;
        }

        body["thinking"] = new JsonObject { ["type"] = "disabled" };
        body["enable_thinking"] = false;
        body["reasoning_effort"] = "none";
    }

}

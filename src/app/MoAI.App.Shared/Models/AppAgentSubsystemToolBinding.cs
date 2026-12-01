using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoAI.App.Models;

/// <summary>
/// 应用绑定的子系统能力工具（app_agent_config.subsystem_tools 元素）：
/// 指向某子系统开放面（/api/open）能力清单中的一个 MCP 工具，运行时由
/// SubsystemAppToolProvider 装配为子系统工具（Kind=subsystem，经 call_tool 调用）.
/// </summary>
public class AppAgentSubsystemToolBinding
{
    /// <summary>子系统接入 id（access_app.id）.</summary>
    [JsonPropertyName("subsystemId")]
    public Guid SubsystemId { get; set; }

    /// <summary>能力 id（子系统开放面能力清单内）.</summary>
    [JsonPropertyName("capabilityId")]
    public string CapabilityId { get; set; } = string.Empty;

    /// <summary>工具名（子系统开放面 MCP tool name）.</summary>
    [JsonPropertyName("tool")]
    public string Tool { get; set; } = string.Empty;
}

/// <summary>
/// <see cref="AppAgentSubsystemToolBinding"/> 列表与 app_agent_config.subsystem_tools JSON 文本的转换
/// （App.Shared 公开供跨模块解析；App.Core 的 AppAgentConfigJson 内部封装亦委托本实现）.
/// </summary>
public static class AppAgentSubsystemToolJson
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 解析 JSON 对象数组（绑定的子系统能力工具）；空串/非法/非法元素返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>[{"subsystemId":"...","capabilityId":"telemetry","tool":"search_logs"}]</c>.</param>
    /// <returns>绑定列表.</returns>
    public static List<AppAgentSubsystemToolBinding> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<AppAgentSubsystemToolBinding>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<AppAgentSubsystemToolBinding>>(json, SerializerOptions)
                ?.Where(x => x.SubsystemId != Guid.Empty
                    && !string.IsNullOrWhiteSpace(x.CapabilityId)
                    && !string.IsNullOrWhiteSpace(x.Tool))
                .ToList() ?? new List<AppAgentSubsystemToolBinding>();
        }
        catch (JsonException)
        {
            return new List<AppAgentSubsystemToolBinding>();
        }
    }

    /// <summary>
    /// 序列化子系统能力工具绑定列表为 JSON 数组文本.
    /// </summary>
    /// <param name="bindings">绑定列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string Serialize(IEnumerable<AppAgentSubsystemToolBinding> bindings)
        => JsonSerializer.Serialize(bindings.ToList(), SerializerOptions);
}

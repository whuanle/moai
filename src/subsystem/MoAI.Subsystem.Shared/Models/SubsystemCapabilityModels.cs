using System.Text.Json.Serialization;

namespace MoAI.Subsystem.Models;

/// <summary>
/// 子系统开放面能力清单协议模型（GET {BaseUrl}/api/open/capabilities）：
/// 子系统固定暴露的对外能力声明，MoAI 经能力探测代理拉取（mesh token 鉴权，5 分钟缓存），
/// 团队应用编辑器「子系统能力」下拉与运行时工具装配共用本模型.
/// </summary>
public class SubsystemCapabilityCatalog
{
    /// <summary>子系统自述.</summary>
    [JsonPropertyName("subsystem")]
    public SubsystemCapabilityHeader Subsystem { get; set; } = new();

    /// <summary>能力清单.</summary>
    [JsonPropertyName("capabilities")]
    public IReadOnlyList<SubsystemCapability> Capabilities { get; set; } = [];
}

/// <summary>
/// 子系统自述头.
/// </summary>
public class SubsystemCapabilityHeader
{
    /// <summary>子系统名称.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>子系统描述.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// 子系统能力（一组相关 MCP 工具的语义分组）.
/// </summary>
public class SubsystemCapability
{
    /// <summary>能力 id（子系统内唯一，如 telemetry）.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>能力名称.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>能力描述.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>能力提供的工具列表.</summary>
    [JsonPropertyName("tools")]
    public IReadOnlyList<SubsystemCapabilityTool> Tools { get; set; } = [];
}

/// <summary>
/// 子系统能力工具（= 子系统开放面 MCP endpoint 的一个 MCP tool）.
/// </summary>
public class SubsystemCapabilityTool
{
    /// <summary>工具名（MCP tool name，子系统内唯一）.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>工具标题.</summary>
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>工具描述.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>入参 JSON Schema 文本（可选，缺省=无参）.</summary>
    [JsonPropertyName("inputSchema")]
    public string? InputSchema { get; set; }
}

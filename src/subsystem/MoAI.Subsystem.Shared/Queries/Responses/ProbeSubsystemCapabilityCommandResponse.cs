namespace MoAI.Subsystem.Queries.Responses;

/// <summary>
/// 能力探测结果：开放面在线状态与能力/工具计数.
/// </summary>
public class ProbeSubsystemCapabilityCommandResponse
{
    /// <summary>开放面是否在线.</summary>
    public bool Online { get; init; }

    /// <summary>离线原因（在线为空）.</summary>
    public string? Error { get; init; }

    /// <summary>能力数量.</summary>
    public int CapabilityCount { get; init; }

    /// <summary>工具总数.</summary>
    public int ToolCount { get; init; }
}

using System.Text.Json;

namespace MoAI.Subsystem.Services;

/// <summary>
/// [已废弃] 委托 SSO 回调地址列表（历史多入口模型）JSON 列文本解析；子系统行已改为单一基地址
/// （见 <see cref="SubsystemBaseUrl"/>），本工具仅服务存量列的兜底解析.
/// </summary>
public static class SubsystemCallbacks
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 解析实体列文本为地址列表（空/损坏文本回退空列表）.
    /// </summary>
    /// <param name="json">实体列文本.</param>
    /// <returns>返回地址列表（保序）.</returns>
    public static List<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

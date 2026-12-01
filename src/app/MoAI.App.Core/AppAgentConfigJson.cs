using System.Text.Json;
using MoAI.App.Models;

namespace MoAI.App;

/// <summary>
/// <c>app_agent_config</c> 中 JSON 文本列（<c>wiki_ids</c> / <c>plugins</c> / <c>quick_inputs</c>）的读写辅助.
/// </summary>
internal static class AppAgentConfigJson
{
    /// <summary>
    /// 解析 JSON 数字数组（知识库 id）；空串/非法内容返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>[1,2]</c>.</param>
    /// <returns>知识库 id 列表.</returns>
    public static List<long> ParseLongList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<long>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<long>>(json) ?? new List<long>();
        }
        catch (JsonException)
        {
            return new List<long>();
        }
    }

    /// <summary>
    /// 解析 JSON 数字数组（绑定专家提示词 id）；空串/非法内容返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>[1,2]</c>.</param>
    /// <returns>提示词 id 列表.</returns>
    public static List<int> ParseIntList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<int>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<int>>(json)?.Where(x => x > 0).ToList() ?? new List<int>();
        }
        catch (JsonException)
        {
            return new List<int>();
        }
    }

    /// <summary>
    /// 解析 JSON uuid 字符串数组（插件 id）；空串/非法内容返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>["...uuid..."]</c>.</param>
    /// <returns>插件 id 列表.</returns>
    public static List<Guid> ParseGuidList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<Guid>();
        }

        try
        {
            var raw = JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            var result = new List<Guid>();
            foreach (var item in raw)
            {
                if (Guid.TryParse(item, out var id) && id != Guid.Empty)
                {
                    result.Add(id);
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return new List<Guid>();
        }
    }

    /// <summary>
    /// 序列化知识库 id 列表为 JSON 数组文本.
    /// </summary>
    /// <param name="wikiIds">知识库 id 列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializeWikiIds(IEnumerable<long> wikiIds)
        => JsonSerializer.Serialize(wikiIds.ToList());

    /// <summary>
    /// 序列化知识图谱 id 列表为 JSON 数组文本.
    /// </summary>
    /// <param name="graphIds">知识图谱 id 列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializeGraphIds(IEnumerable<long> graphIds)
        => JsonSerializer.Serialize(graphIds.ToList());

    /// <summary>
    /// 序列化为 JSON uuid 字符串数组文本（插件 id）.
    /// </summary>
    /// <param name="pluginIds">插件 id 列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializePluginIds(IEnumerable<Guid> pluginIds)
        => JsonSerializer.Serialize(pluginIds.Select(x => x.ToString()).ToList());

    /// <summary>
    /// 序列化数字 id 列表为 JSON 数组文本（绑定专家提示词 id）.
    /// </summary>
    /// <param name="ids">提示词 id 列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializeInts(IEnumerable<int> ids)
        => JsonSerializer.Serialize(ids.ToList());

    /// <summary>
    /// 解析 JSON 字符串数组（快捷输入）；空串/非法内容返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>["帮我总结要点"]</c>.</param>
    /// <returns>非空字符串列表.</returns>
    public static List<string> ParseStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<string>();
        }

        try
        {
            var raw = JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            return raw.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
        }
        catch (JsonException)
        {
            return new List<string>();
        }
    }

    /// <summary>
    /// 序列化字符串列表为 JSON 数组文本（快捷输入）.
    /// </summary>
    /// <param name="items">字符串列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializeStrings(IEnumerable<string> items)
        => JsonSerializer.Serialize(items.ToList());

    /// <summary>
    /// 解析 JSON 对象文本为 <see cref="JsonElement"/>；空串/非法内容返回空对象 <c>{}</c>.
    /// </summary>
    /// <param name="json">JSON 文本.</param>
    /// <returns>JSON 对象元素.</returns>
    public static JsonElement ParseJsonObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object?>());
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? document.RootElement.Clone()
                : JsonSerializer.SerializeToElement(new Dictionary<string, object?>());
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object?>());
        }
    }

    /// <summary>
    /// 解析 JSON 对象数组（绑定的子系统能力工具）；空串/非法/非法元素返回空列表.
    /// </summary>
    /// <param name="json">JSON 文本，如 <c>[{"subsystemId":"...","capabilityId":"telemetry","tool":"search_logs"}]</c>.</param>
    /// <returns>绑定列表.</returns>
    public static List<AppAgentSubsystemToolBinding> ParseSubsystemTools(string? json)
        => AppAgentSubsystemToolJson.Parse(json);

    /// <summary>
    /// 序列化子系统能力工具绑定列表为 JSON 数组文本.
    /// </summary>
    /// <param name="bindings">绑定列表.</param>
    /// <returns>JSON 文本.</returns>
    public static string SerializeSubsystemTools(IEnumerable<AppAgentSubsystemToolBinding> bindings)
        => AppAgentSubsystemToolJson.Serialize(bindings);
}

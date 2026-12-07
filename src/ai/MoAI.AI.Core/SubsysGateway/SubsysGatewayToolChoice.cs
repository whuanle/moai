using System.Text.Json;
using Microsoft.Extensions.AI;

namespace MoAI.AI.SubsysGateway;

/// <summary>Responses 工具选择约束到渠道 ChatOptions 的无损映射.</summary>
public static class SubsysGatewayToolChoice
{
    /// <summary>解析缺省、标准模式或具名函数；非法约束拒绝，不静默降级.</summary>
    public static ChatToolMode? Parse(JsonElement? choice, IReadOnlyList<AITool> tools)
    {
        if (choice is null || choice.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var value = choice.Value;
        if (value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() switch
            {
                "auto" => ChatToolMode.Auto,
                "none" => ChatToolMode.None,
                "required" when tools.Count > 0 => ChatToolMode.RequireAny,
                _ => throw new JsonException("Invalid tool_choice."),
            };
        }

        if (value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("type", out var type) && type.GetString() == "function"
            && value.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
            && tools.Any(tool => tool.Name == name.GetString()))
        {
            return ChatToolMode.RequireSpecific(name.GetString()!);
        }

        throw new JsonException("Invalid tool_choice.");
    }
}

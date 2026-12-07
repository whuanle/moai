using System;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// 网关声明式工具：把 Responses 请求里的 tools 函数声明包装为 M.E.AI <see cref="AIFunctionDeclaration"/>，
/// 只向模型透出 name/description/参数 schema，网关不执行——模型发起 function_call 后
/// 由网关原样回传，调用方执行后再以全量 input 续问.
/// </summary>
public sealed class SubsysGatewayToolFunction : AIFunctionDeclaration
{
    private static readonly JsonElement EmptyObjectSchema = JsonSerializer.SerializeToElement(new { type = "object" });

    private readonly string _name;

    private readonly string _description;

    private readonly JsonElement _parameters;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsysGatewayToolFunction"/> class.
    /// </summary>
    /// <param name="name">工具名称.</param>
    /// <param name="description">功能描述（可空）.</param>
    /// <param name="parameters">参数 JSON Schema（非对象时回退空 object schema）.</param>
    public SubsysGatewayToolFunction(string name, string? description, JsonElement parameters)
    {
        _name = name;
        _description = description ?? string.Empty;
        _parameters = parameters.ValueKind == JsonValueKind.Object ? parameters : EmptyObjectSchema;
    }

    /// <inheritdoc/>
    public override string Name => _name;

    /// <inheritdoc/>
    public override string Description => _description;

    /// <inheritdoc/>
    public override JsonElement JsonSchema => _parameters;
}

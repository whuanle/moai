namespace MoAI.Subsystem.Client.Mesh;

/// <summary>
/// mesh 调用方上下文：开放面中间件验签成功后写入 HttpContext.Items
///（<see cref="MeshAuthDefaults.CallerContextItemKey"/>），业务逻辑据此区分调用方与做范围控制.
/// </summary>
public sealed class MeshCallerContext
{
    /// <summary>调用方接入 id（token sub）.</summary>
    public Guid AccessAppId { get; init; }

    /// <summary>调用方 appid（token appkey claim；MoAI 平台自签 token 为 moai-platform）.</summary>
    public string AppKey { get; init; } = string.Empty;

    /// <summary>
    /// 授予的调用范围集合（token scopes claim）；空集合 = 未配置 = 全量放行.
    /// </summary>
    public IReadOnlySet<string> Scopes { get; init; } = new HashSet<string>();
}

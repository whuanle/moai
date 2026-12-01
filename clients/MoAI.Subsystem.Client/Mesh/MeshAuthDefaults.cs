namespace MoAI.Subsystem.Client.Mesh;

/// <summary>
/// mesh token 协议常量（与 MoAI 服务端 SubsystemAuthDefaults 对应，子系统侧镜像）：
/// token 由 MoAI RSA 私钥签发（aud = 发起方地址 + "|subsystem"，typ=access_token），
/// 子系统开放面以 MoAI 公钥验签，能验不能造.
/// </summary>
public static class MeshAuthDefaults
{
    /// <summary>token 受众后缀（实际 aud = MoAI 地址 + 此后缀，以公钥端点下发的 audience 为准）.</summary>
    public const string AudienceSuffix = "|subsystem";

    /// <summary>token 类型（header typ 与 claim 同值）.</summary>
    public const string TokenTypeAccess = "access_token";

    /// <summary>接入 appid claim.</summary>
    public const string ClaimAppKey = "appkey";

    /// <summary>接入 id claim.</summary>
    public const string ClaimSubsystemId = "subsystemid";

    /// <summary>token 类型 claim.</summary>
    public const string ClaimTokenType = "token_type";

    /// <summary>调用范围 claim（JSON 字符串数组文本，目录见 MoAI SubsystemScopes）；空/缺失 = 全量放行.</summary>
    public const string ClaimScopes = "scopes";

    /// <summary>HttpContext.Items 中存放 <see cref="MeshCallerContext"/> 的 key.</summary>
    public const string CallerContextItemKey = "MoAI.MeshCallerContext";

    /// <summary>MoAI 平台自身出站调用使用的固定 appid（caller 白名单可据此识别）.</summary>
    public const string PlatformAppKey = "moai-platform";

    /// <summary>公钥分发端点路径（相对 MoAI 地址）.</summary>
    public const string PublicKeyPath = "/api/subsys/mesh/public-key";
}

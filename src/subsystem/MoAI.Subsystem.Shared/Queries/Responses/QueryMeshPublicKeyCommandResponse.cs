namespace MoAI.Subsystem.Queries.Responses;

/// <summary>
/// mesh token 公钥分发响应：子系统开放面（/api/open/**）据此验签 mesh token，
/// 公钥只能验签不能签发；keyId 变化时（平台换钥）子系统应重新拉取.
/// </summary>
public class QueryMeshPublicKeyCommandResponse
{
    /// <summary>公钥标识（公钥模数 SHA256 前 16 位 hex）：验签失败且 keyId 与本地缓存不一致时重拉.</summary>
    public string KeyId { get; init; } = string.Empty;

    /// <summary>签名算法，固定 RS256.</summary>
    public string Algorithm { get; init; } = "RS256";

    /// <summary>公钥 PEM（SPKI 格式）.</summary>
    public string PublicKeyPem { get; init; } = string.Empty;

    /// <summary>token 签发者（iss），子系统验签可选项校验.</summary>
    public string Issuer { get; init; } = string.Empty;

    /// <summary>token 受众（aud，= 发起方地址 + "|subsystem"）.</summary>
    public string Audience { get; init; } = string.Empty;
}

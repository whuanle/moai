namespace MoAI.Subsystem.Services;

/// <summary>
/// MoAI 平台自签 mesh token（出站调用子系统开放面用）：平台自身不是接入行，
/// 以固定常量身份（appid=<see cref="SubsystemSelfIdentity.AppKey"/>）直接内存签发，
/// 子系统开放面按公钥验签接受，caller appid 为 <see cref="SubsystemSelfIdentity.AppKey"/>.
/// </summary>
public interface ISubsysSelfTokenProvider
{
    /// <summary>
    /// 获取平台自签 mesh token（内存缓存，到期前自动换发）.
    /// </summary>
    /// <returns>返回 JWT access token.</returns>
    string GetAccessToken();
}

/// <summary>
/// MoAI 平台自身在 mesh 中的固定身份（不落库，不存在对应接入行）.
/// </summary>
public static class SubsystemSelfIdentity
{
    /// <summary>平台自身接入 id（固定常量，仅供 token sub/上下文标识使用）.</summary>
    public static readonly Guid AppId = new("8E4A1C67-3B2D-4F5E-9A0B-1C2D3E4F5A6B");

    /// <summary>平台自身 appid（子系统开放面 caller 白名单可据此识别 MoAI 平台）.</summary>
    public const string AppKey = "moai-platform";

    /// <summary>平台自身名称.</summary>
    public const string Name = "MoAI 平台";
}

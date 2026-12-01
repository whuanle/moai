using System;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 子系统基地址协议：子系统接入只登记一个对外基地址（origin），委托 SSO 回调地址固定为
/// 「基地址 + <see cref="CallbackPath"/>」由服务端拼接，子系统不得自带回调路径；
/// 后续子系统服务能力（MCP）调用同源复用该地址。
/// 所有对外 URL 均经 <see cref="Uri"/> 强解析后重组，不信任原始字符串
/// （防 userinfo/@、query、fragment、嵌套路径等套层混淆）。
/// </summary>
public static class SubsystemBaseUrl
{
    /// <summary>
    /// 委托 SSO 回调固定路径（MoAI 协议，子系统必须实现该路由）.
    /// </summary>
    public const string CallbackPath = "/sso/callback";

    /// <summary>
    /// 严格规范化基地址（录入校验）：须为 http(s) 根地址——不允许 userinfo、路径、query、fragment，
    /// 输出规范 origin（host 小写、默认端口归一，如 https://trusted.com:443 → https://trusted.com）.
    /// </summary>
    /// <param name="raw">原始输入.</param>
    /// <param name="origin">输出规范 origin（成功时），失败为空串.</param>
    /// <returns>是否合法.</returns>
    public static bool TryNormalize(string? raw, out string origin)
    {
        origin = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        // 任何「多套一层」的成分都直接拒绝：账号信息 / 非根路径 / 查询参数 / 锚点
        if (!string.IsNullOrEmpty(uri.UserInfo)
            || (uri.AbsolutePath != "/" && uri.AbsolutePath != string.Empty)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority);
        return origin.Length > 0;
    }

    /// <summary>
    /// 宽松提取 origin：仅要求 http(s) 且不含 userinfo，允许带路径/参数/锚点；
    /// 仅用于存量 callback_urls 首项的迁移与兜底解析.
    /// </summary>
    /// <param name="url">原始 URL.</param>
    /// <param name="origin">输出规范 origin（成功时），失败为空串.</param>
    /// <returns>是否合法.</returns>
    public static bool TryExtractOrigin(string? url, out string origin)
    {
        origin = string.Empty;
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority);
        return origin.Length > 0;
    }

    /// <summary>
    /// 拼接委托 SSO 固定回调地址（origin + <see cref="CallbackPath"/>）；基地址已保证无 query/fragment，追加参数安全.
    /// </summary>
    /// <param name="origin">规范 origin.</param>
    /// <returns>返回完整回调地址.</returns>
    public static string BuildCallbackUrl(string origin)
    {
        return origin.TrimEnd('/') + CallbackPath;
    }

    /// <summary>
    /// 接入行生效基地址：base_url 优先；为空则回退解析存量 callback_urls 首项 origin（未迁移行）；
    /// 空串=未配置（未开放委托登录）.
    /// </summary>
    /// <param name="baseUrl">实体 base_url 列.</param>
    /// <param name="callbackUrlsJson">实体 callback_urls 列（JSON 数组文本）.</param>
    /// <returns>返回规范 origin 或空串.</returns>
    public static string GetEffective(string baseUrl, string callbackUrlsJson)
    {
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            return baseUrl.Trim();
        }

        var callbacks = SubsystemCallbacks.Parse(callbackUrlsJson);
        return callbacks.Count > 0 && TryExtractOrigin(callbacks[0], out var origin) ? origin : string.Empty;
    }

    /// <summary>
    /// origin 一致性比较（scheme+host+port，大小写不敏感）；Hub Origin 钉扎等场景共用，
    /// 两侧都经解析重组（含 userinfo 或非 http(s) 的输入一律视为不匹配）.
    /// </summary>
    /// <param name="left">URL 或 origin.</param>
    /// <param name="right">URL 或 origin.</param>
    /// <returns>是否同源.</returns>
    public static bool IsSameOrigin(string? left, string? right)
    {
        return TryExtractOrigin(left, out var leftOrigin)
            && TryExtractOrigin(right, out var rightOrigin)
            && string.Equals(leftOrigin, rightOrigin, StringComparison.OrdinalIgnoreCase);
    }
}

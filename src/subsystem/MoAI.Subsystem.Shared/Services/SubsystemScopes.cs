using System;
using System.Collections.Generic;
using System.Text.Json;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 服务间调用（mesh token）scope 目录：access_app.mesh_scopes 存 JSON 字符串数组，
/// 随机器 token 的 <see cref="SubsystemAuthDefaults.ClaimScopes"/> claim 下发；
/// MoAI 机器面（/api/subsys/**）与各子系统开放面（/api/open/**）按本目录拦截。
/// 约定：claim/列值为空数组或空串 = 未配置 = 全量放行（存量接入兼容）。
/// </summary>
public static class SubsystemScopes
{
    /// <summary>子系统模型网关（/api/subsys/ai/**，OpenAI 兼容调模型）.</summary>
    public const string AiInvoke = "ai:invoke";

    /// <summary>委托 SSO（委托码签发/兑换/刷新/撤销，/api/subsys/sso/*）.</summary>
    public const string SsoDelegate = "sso:delegate";

    /// <summary>模型目录（/api/subsys/system/models/*）.</summary>
    public const string ModelsRead = "models:read";

    /// <summary>用户目录（/api/subsys/system/users/*）.</summary>
    public const string UsersRead = "users:read";

    /// <summary>团队目录（/api/subsys/system/teams/*）.</summary>
    public const string TeamsRead = "teams:read";

    /// <summary>组织目录（/api/subsys/system/org/*）.</summary>
    public const string OrgRead = "org:read";

    /// <summary>系统消息发送（/api/subsys/system/messages/*）.</summary>
    public const string MessagesSend = "messages:send";

    /// <summary>系统通知发送（/api/subsys/system/notifications/*）.</summary>
    public const string NotificationsSend = "notifications:send";

    /// <summary>事件订阅（/hub/subsys 与 /api/subsys/events*）.</summary>
    public const string EventsSubscribe = "events:subscribe";

    /// <summary>能力调用（各子系统开放面 /api/open/*：能力发现 + MCP 工具）.</summary>
    public const string CapabilityInvoke = "capability:invoke";

    /// <summary>应用访问 token 签发（/api/subsys/system/app-tokens）.</summary>
    public const string AppTokensIssue = "app-tokens:issue";

    /// <summary>接入自省（heartbeat/info/grants 等，默认保留）.</summary>
    public const string SelfManage = "self:manage";

    /// <summary>
    /// 全量 scope 集合（管理端「全量」选项与目录枚举用）.
    /// </summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        AiInvoke,
        SsoDelegate,
        ModelsRead,
        UsersRead,
        TeamsRead,
        OrgRead,
        MessagesSend,
        NotificationsSend,
        EventsSubscribe,
        CapabilityInvoke,
        AppTokensIssue,
        SelfManage,
    };

    /// <summary>
    /// 解析 mesh_scopes 列 / scopes claim 文本（JSON 字符串数组）为集合；
    /// 空值、空数组或解析失败一律返回空集合（= 未配置 = 全量放行）.
    /// </summary>
    /// <param name="scopesJson">JSON 字符串数组文本.</param>
    /// <returns>scope 集合；未配置返回空集合.</returns>
    public static IReadOnlySet<string> Parse(string? scopesJson)
    {
        if (string.IsNullOrWhiteSpace(scopesJson))
        {
            return EmptySet;
        }

        try
        {
            using var document = JsonDocument.Parse(scopesJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return EmptySet;
            }

            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        set.Add(value);
                    }
                }
            }

            return set;
        }
        catch (JsonException)
        {
            return EmptySet;
        }
    }

    /// <summary>
    /// 判定调用方是否具备所需 scope（空配置 = 全量放行）.
    /// </summary>
    /// <param name="granted">已授予 scope 集合.</param>
    /// <param name="required">所需 scope.</param>
    /// <returns>是否放行.</returns>
    public static bool HasScope(IReadOnlySet<string> granted, string required)
    {
        return granted.Count == 0 || granted.Contains(required);
    }

    /// <summary>
    /// 序列化 scope 集合为 mesh_scopes 列 / claim 文本（空集合序列化为 "[]"）.
    /// </summary>
    /// <param name="scopes">scope 集合.</param>
    /// <returns>JSON 字符串数组文本.</returns>
    public static string Serialize(IEnumerable<string> scopes)
    {
        return JsonSerializer.Serialize(scopes);
    }

    private sealed class EmptyScopeSet : IReadOnlySet<string>
    {
        public int Count => 0;

        public bool Contains(string item) => false;

        public bool IsProperSubsetOf(IEnumerable<string> other) => true;

        public bool IsProperSupersetOf(IEnumerable<string> other) => false;

        public bool IsSubsetOf(IEnumerable<string> other) => true;

        public bool IsSupersetOf(IEnumerable<string> other) => true;

        public bool Overlaps(IEnumerable<string> other) => false;

        public bool SetEquals(IEnumerable<string> other)
        {
            foreach (var _ in other)
            {
                return false;
            }

            return true;
        }

        public IEnumerator<string> GetEnumerator()
        {
            yield break;
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => Array.Empty<string>().GetEnumerator();
    }

    /// <summary>空 scope 集合单例.</summary>
    public static readonly IReadOnlySet<string> EmptySet = new EmptyScopeSet();
}

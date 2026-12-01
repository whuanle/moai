using System;
using System.Collections.Generic;
using System.Linq;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 接入 scope 录入守卫：请求携带的 scope 集合按 <see cref="SubsystemScopes"/> 目录过滤、去重；
/// 空集合序列化为 "[]"（= 未配置 = 全量放行，存量行兼容）.
/// </summary>
public static class SubsystemScopeGuard
{
    /// <summary>
    /// 规范化 scope 集合并序列化为 mesh_scopes 列文本；目录外的值静默丢弃.
    /// </summary>
    /// <param name="scopes">请求 scope 集合.</param>
    /// <returns>JSON 字符串数组文本.</returns>
    public static string Normalize(IEnumerable<string>? scopes)
    {
        if (scopes == null)
        {
            return "[]";
        }

        var catalog = SubsystemScopes.All.ToHashSet(StringComparer.Ordinal);
        var normalized = scopes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .Where(catalog.Contains)
            .ToList();
        return SubsystemScopes.Serialize(normalized);
    }
}

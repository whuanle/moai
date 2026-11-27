using MoAI.Database.Enums;

namespace MoAI.Org.Services;

/// <summary>
/// 组织方向的统一 path 判定：当前、当前及祖先、当前及后代.
/// </summary>
public static class OrgRoleScopeMatcher
{
    /// <summary>
    /// 判断候选组织是否命中所选组织方向.
    /// </summary>
    /// <param name="selectedPath">所选组织路径.</param>
    /// <param name="scope">方向.</param>
    /// <param name="candidatePath">候选组织路径.</param>
    /// <returns>是否命中.</returns>
    public static bool IsMatch(string selectedPath, OrgGrantScope scope, string candidatePath) => scope switch
    {
        OrgGrantScope.Self => string.Equals(selectedPath, candidatePath, StringComparison.Ordinal),
        OrgGrantScope.Up => selectedPath.StartsWith(candidatePath, StringComparison.Ordinal),
        OrgGrantScope.Down => candidatePath.StartsWith(selectedPath, StringComparison.Ordinal),
        _ => false,
    };
}

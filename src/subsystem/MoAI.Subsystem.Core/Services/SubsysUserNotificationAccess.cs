using Maomi;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Enums;
using MoAI.Org.Services;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 用户委托的实时准入校验；REST、刷新与通知共用，不使用过期授权缓存.
/// </summary>
[InjectOnScoped]
public class SubsysUserNotificationAccess(DatabaseContext databaseContext)
{
    /// <summary>批量读取可用用户当前版本，供通知投递核验原始版本.</summary>
    public Task<Dictionary<long, long>> VersionsAsync(IReadOnlyCollection<long> userIds, CancellationToken ct)
        => databaseContext.Users.AsNoTracking().Where(x => userIds.Contains(x.Id) && !x.IsDisable)
            .ToDictionaryAsync(x => x.Id, x => x.AuthVersion, ct);

    /// <summary>投递与握手复核原始会话鉴权版本，不为旧会话刷新版本.</summary>
    public async Task<bool> IsValidAsync(Guid appId, long userId, long version, CancellationToken ct)
    {
        var versionMatches = await databaseContext.Users.AsNoTracking()
            .AnyAsync(x => x.Id == userId && !x.IsDisable && x.AuthVersion == version, ct);
        return versionMatches && (await AllowedAsync(appId, [userId], ct)).Contains(userId);
    }

    /// <summary>
    /// 返回接入当前可订阅的启用用户（团队授权∪组织授权）.
    /// </summary>
    /// <param name="appId">接入.</param>
    /// <param name="userIds">用户集合.</param>
    /// <param name="ct">取消令牌.</param>
    /// <returns>可用用户集合.</returns>
    public async Task<HashSet<long>> AllowedAsync(Guid appId, IReadOnlyCollection<long> userIds, CancellationToken ct)
    {
        var app = await databaseContext.AccessApps.AsNoTracking().FirstOrDefaultAsync(
            x => x.Id == appId && x.Level == AccessAppLevel.System && x.Status == AccessAppStatus.Enabled, ct);
        if (app == null || app.AppType != AccessAppType.Subsystem
            || SubsystemBaseUrl.GetEffective(app.BaseUrl, app.CallbackUrls).Length == 0) return [];
        var enabled = await databaseContext.Users.Where(x => userIds.Contains(x.Id) && !x.IsDisable)
            .Select(x => x.Id).ToArrayAsync(ct);
        var teams = databaseContext.TeamUsers.Where(x => enabled.Contains(x.UserId));
        if (app.TeamScope == SubsystemTeamScope.SpecifiedTeams)
        {
            teams = teams.Where(x => databaseContext.SubsystemTeamAuths.Any(
                a => a.SubsystemId == appId && a.TeamId == x.TeamId));
        }

        var allowed = (await teams.Select(x => x.UserId).Distinct().ToArrayAsync(ct)).ToHashSet();
        var grants = await databaseContext.OrgGrants.Where(x => x.ResourceType == (int)OrgGrantResourceType.Subsystem
            && x.ResourceId == appId.ToString()).Select(x => new { x.OrgRoleId, x.Scope }).ToArrayAsync(ct);
        if (grants.Length == 0) return allowed;
        var paths = await databaseContext.OrgRoles.Select(x => new { x.Id, x.Path }).ToDictionaryAsync(x => x.Id, x => x.Path, ct);
        var userRoles = await databaseContext.OrgUserRoles.Where(x => enabled.Contains(x.UserId))
            .Select(x => new { x.UserId, x.RoleId }).ToArrayAsync(ct);
        foreach (var role in userRoles)
        {
            if (paths.TryGetValue(role.RoleId, out var userPath) && grants.Any(g =>
                paths.TryGetValue(g.OrgRoleId, out var selectedPath)
                && OrgRoleScopeMatcher.IsMatch(selectedPath, (OrgGrantScope)g.Scope, userPath)))
            {
                allowed.Add(role.UserId);
            }
        }

        return allowed;
    }
}

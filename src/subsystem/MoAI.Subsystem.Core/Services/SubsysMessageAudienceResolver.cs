using Maomi;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Infra.Exceptions;
using MoAI.Org.Services;
using MoAI.Subsystem.Models;

namespace MoAI.Subsystem.Services;

/// <summary>
/// 临时受众批量解析，不改变团队/组织授权；包含并集减排除并集.
/// </summary>
[InjectOnScoped]
public class SubsysMessageAudienceResolver(DatabaseContext databaseContext)
{
    /// <summary>
    /// 解析并校验选择，只返回启用用户.
    /// </summary>
    /// <param name="include">包含.</param>
    /// <param name="exclude">排除.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>去重用户.</returns>
    public async Task<long[]> ResolveAsync(SubsysMessageAudience include, SubsysMessageAudience exclude, CancellationToken cancellationToken)
    {
        var userIds = include.UserIds.Concat(exclude.UserIds).Distinct().ToArray();
        var teamIds = include.TeamIds.Concat(exclude.TeamIds).Distinct().ToArray();
        if (await databaseContext.Users.CountAsync(x => userIds.Contains(x.Id), cancellationToken) != userIds.Length)
        {
            throw new BusinessException("指定用户不存在.") { StatusCode = 400 };
        }

        if (await databaseContext.Teams.CountAsync(x => teamIds.Contains(x.Id), cancellationToken) != teamIds.Length)
        {
            throw new BusinessException("指定团队不存在.") { StatusCode = 400 };
        }

        var selections = include.Organizations.Concat(exclude.Organizations).ToArray();
        var roles = selections.Length == 0 ? [] : await databaseContext.OrgRoles
            .Select(x => new OrgGrantedRoleInfo { OrgRoleId = x.Id, Path = x.Path }).ToArrayAsync(cancellationToken);
        var roleMap = roles.ToDictionary(x => x.OrgRoleId);
        if (selections.Any(x => !roleMap.ContainsKey(x.OrgRoleId)))
        {
            throw new BusinessException("指定组织不存在.") { StatusCode = 400 };
        }

        var members = await databaseContext.TeamUsers.Where(x => teamIds.Contains(x.TeamId))
            .Select(x => new { x.TeamId, x.UserId }).ToArrayAsync(cancellationToken);
        int[] Expand(SubsysMessageAudience audience) => roles.Where(candidate => audience.Organizations.Any(
            selection => OrgRoleScopeMatcher.IsMatch(roleMap[selection.OrgRoleId].Path, selection.Scope, candidate.Path)))
            .Select(x => x.OrgRoleId).ToArray();
        var includeRoles = Expand(include);
        var excludeRoles = Expand(exclude);
        var expandedRoles = includeRoles.Concat(excludeRoles).Distinct().ToArray();
        var orgUsers = await databaseContext.OrgUserRoles.Where(x => expandedRoles.Contains(x.RoleId))
            .Select(x => new { x.RoleId, x.UserId }).ToArrayAsync(cancellationToken);

        HashSet<long> Select(SubsysMessageAudience audience, int[] selectedRoles)
        {
            var result = audience.UserIds.ToHashSet();
            result.UnionWith(members.Where(x => audience.TeamIds.Contains(x.TeamId)).Select(x => x.UserId));
            result.UnionWith(orgUsers.Where(x => selectedRoles.Contains(x.RoleId)).Select(x => x.UserId));
            return result;
        }

        var included = Select(include, includeRoles);
        var excluded = Select(exclude, excludeRoles);
        return await databaseContext.Users.Where(x => !x.IsDisable
            && (include.AllUsers || included.Contains(x.Id)) && !excluded.Contains(x.Id))
            .Select(x => x.Id).OrderBy(x => x).ToArrayAsync(cancellationToken);
    }
}

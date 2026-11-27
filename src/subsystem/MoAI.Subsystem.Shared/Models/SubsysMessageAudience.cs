using FluentValidation;
using Mediator;
using MoAI.Database.Enums;

namespace MoAI.Subsystem.Models;

/// <summary>
/// 临时消息受众选择；多项取并集，不写入资源授权表.
/// </summary>
public class SubsysMessageAudience : IModelValidator<SubsysMessageAudience>
{
    /// <summary>
    /// 是否包含全部启用用户（排除选择不得设置）.
    /// </summary>
    public bool AllUsers { get; init; }

    /// <summary>
    /// MoAI 用户 id，最多 1000 项.
    /// </summary>
    public IReadOnlyList<long> UserIds { get; init; } = [];

    /// <summary>
    /// 团队 id，最多 100 项.
    /// </summary>
    public IReadOnlyList<long> TeamIds { get; init; } = [];

    /// <summary>
    /// 组织及方向，最多 100 项.
    /// </summary>
    public IReadOnlyList<SubsysMessageOrgSelection> Organizations { get; init; } = [];

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<SubsysMessageAudience> validate)
    {
        validate.RuleFor(x => x.UserIds).NotNull().Must(x => x == null || x.Count <= 1000);
        validate.RuleForEach(x => x.UserIds).GreaterThan(0);
        validate.RuleFor(x => x.TeamIds).NotNull().Must(x => x == null || x.Count <= 100);
        validate.RuleForEach(x => x.TeamIds).GreaterThan(0);
        validate.RuleFor(x => x.Organizations).NotNull().Must(x => x == null || x.Count <= 100);
        validate.RuleForEach(x => x.Organizations).NotNull().ChildRules(item =>
        {
            item.RuleFor(x => x.OrgRoleId).GreaterThan(0);
            item.RuleFor(x => x.Scope).IsInEnum();
        });
    }
}

/// <summary>
/// 组织方向选择：self 当前；up 当前及祖先；down 当前及后代.
/// </summary>
public class SubsysMessageOrgSelection
{
    /// <summary>
    /// 组织 id.
    /// </summary>
    public int OrgRoleId { get; init; }

    /// <summary>
    /// 组织方向.
    /// </summary>
    public OrgGrantScope Scope { get; init; }
}

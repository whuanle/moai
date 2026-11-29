using FluentValidation;
using MoAI.Subsystem.Commands;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Infra.Exceptions;
using MoAI.Org.Services;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;
using Xunit;

namespace MoAI.Subsystem.Tests;

public class SubsysMessageTests
{
    [Fact]
    public async Task Audience_UnionMinusExclusions_FiltersDisabled()
    {
        using var db = TestSqliteContext.Create();
        for (var id = 1; id <= 5; id++)
            db.Context.Users.Add(new UserEntity { Id = id, UserName = $"u{id}", Email = "", Password = "", PasswordSalt = "", NickName = "", AvatarPath = "", Phone = "", IsDisable = id == 5 });
        TestSeeds.SeedTeam(db.Context, 10);
        db.Context.TeamUsers.AddRange(new TeamUserEntity { TeamId = 10, UserId = 1 }, new TeamUserEntity { TeamId = 10, UserId = 2 });
        db.Context.OrgRoles.AddRange(
            new OrgRoleEntity { Id = 1, Name = "root", Path = "/1/" },
            new OrgRoleEntity { Id = 2, Name = "child", Path = "/1/2/", ParentId = 1 },
            new OrgRoleEntity { Id = 3, Name = "other", Path = "/3/" });
        db.Context.OrgUserRoles.AddRange(
            new OrgUserRoleEntity { UserId = 2, RoleId = 1 },
            new OrgUserRoleEntity { UserId = 3, RoleId = 2 },
            new OrgUserRoleEntity { UserId = 4, RoleId = 3 });
        await db.Context.SaveChangesAsync();
        var resolver = new SubsysMessageAudienceResolver(db.Context);
        var include = new SubsysMessageAudience { UserIds = [1, 5], TeamIds = [10], Organizations = [new() { OrgRoleId = 1, Scope = OrgGrantScope.Down }] };
        Assert.Equal(new long[] { 1, 3 }, await resolver.ResolveAsync(include, new() { UserIds = [2] }, default));
        Assert.Equal(new long[] { 4 }, await resolver.ResolveAsync(new() { AllUsers = true }, new() { TeamIds = [10], Organizations = [new() { OrgRoleId = 1, Scope = OrgGrantScope.Down }] }, default));
        await Assert.ThrowsAsync<BusinessException>(() => resolver.ResolveAsync(new() { UserIds = [999] }, new(), default));
        await Assert.ThrowsAsync<BusinessException>(() => resolver.ResolveAsync(new() { TeamIds = [999] }, new(), default));
        await Assert.ThrowsAsync<BusinessException>(() => resolver.ResolveAsync(new() { Organizations = [new() { OrgRoleId = 999 }] }, new(), default));
    }

    [Fact]
    public void MessageValidation_RejectsNullEmptyInvalidAndOversizedAudience()
    {
        var validator = new InlineValidator<SendSubsysMessageCommand>();
        SendSubsysMessageCommand.Validate(validator);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y" }).IsValid);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = null! }).IsValid);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = new() { AllUsers = true, UserIds = null! } }).IsValid);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = new() { UserIds = Enumerable.Repeat(1L, 1001).ToArray() } }).IsValid);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = new() { Organizations = [new() { OrgRoleId = 1, Scope = (OrgGrantScope)99 }] } }).IsValid);
        Assert.False(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = new() { AllUsers = true }, Exclude = new() { AllUsers = true } }).IsValid);
        Assert.True(validator.Validate(new SendSubsysMessageCommand { Title = "x", Content = "y", Include = new() { AllUsers = true }, Exclude = new() { UserIds = [1] } }).IsValid);
    }

    [Theory]
    [InlineData(OrgGrantScope.Self, "/1/", false)]
    [InlineData(OrgGrantScope.Self, "/1/2/", true)]
    [InlineData(OrgGrantScope.Up, "/1/", true)]
    [InlineData(OrgGrantScope.Up, "/1/2/3/", false)]
    [InlineData(OrgGrantScope.Down, "/1/2/3/", true)]
    [InlineData(OrgGrantScope.Down, "/1/20/", false)]
    public void Direction_MatchesExistingSemantics(OrgGrantScope scope, string candidate, bool expected)
        => Assert.Equal(expected, OrgRoleScopeMatcher.IsMatch("/1/2/", scope, candidate));

    [Fact]
    public async Task Subscription_RechecksGrantAndDisabledApp()
    {
        using var db = TestSqliteContext.Create();
        db.Context.Users.Add(new UserEntity { Id = 1, UserName = "u", Email = "", Password = "", PasswordSalt = "", NickName = "", AvatarPath = "", Phone = "" });
        TestSeeds.SeedTeam(db.Context, 10);
        db.Context.TeamUsers.Add(new TeamUserEntity { TeamId = 10, UserId = 1 });
        var app = await TestSeeds.SeedSubsysAppAsync(db.Context, "notify-test", scope: SubsystemTeamScope.SpecifiedTeams, callback: "https://bi.test/sso/callback", teamIds: [10]);
        var access = new SubsysUserNotificationAccess(db.Context);
        Assert.Contains(1L, await access.AllowedAsync(app.Id, [1], default));
        Assert.True(await access.IsValidAsync(app.Id, 1, 0, default));
        var user = db.Context.Users.Single(x => x.Id == 1);
        user.AuthVersion = 1;
        await db.Context.SaveChangesAsync();
        Assert.False(await access.IsValidAsync(app.Id, 1, 0, default));
        Assert.True(await access.IsValidAsync(app.Id, 1, 1, default));
        user.IsDisable = true;
        await db.Context.SaveChangesAsync();
        Assert.False(await access.IsValidAsync(app.Id, 1, 1, default));
        user.IsDisable = false;
        await db.Context.SaveChangesAsync();
        db.Context.TeamUsers.RemoveRange(db.Context.TeamUsers);
        await db.Context.SaveChangesAsync();
        Assert.Empty(await access.AllowedAsync(app.Id, [1], default));
        app.Status = AccessAppStatus.Disabled;
        await db.Context.SaveChangesAsync();
        Assert.Empty(await access.AllowedAsync(app.Id, [1], default));
    }
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Infra;
using MoAI.Infra.Services;
using MoAI.Subsystem.Core.Services;
using MoAI.Subsystem.Hubs;
using MoAI.Subsystem.Services;
using Moq;
using StackExchange.Redis;
using StackExchange.Redis.Extensions.Core.Abstractions;
using Xunit;

namespace MoAI.Subsystem.Tests;

public class DelegatedUserAuthenticationTests
{
    [Fact]
    public async Task UserAccess_IsStandardUser_MachineAndRefreshCannotAuthenticate()
    {
        using var fixture = await Fixture.CreateAsync();
        var pair = fixture.Tokens.GenerateUserTokens(fixture.App, fixture.User.Id, 7);
        var result = await fixture.AuthenticateAsync(pair.AccessToken);
        Assert.True(result.Succeeded);
        Assert.Equal(fixture.User.Id.ToString(), result.Principal!.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        Assert.Equal("normal", result.Principal.FindFirst("typ")!.Value);
        Assert.Equal(SubsystemAuthDefaults.TokenTypeUserAccess, result.Principal.FindFirst("token_type")!.Value);
        Assert.False((await fixture.AuthenticateAsync(pair.RefreshToken)).Succeeded);
        Assert.False((await fixture.AuthenticateAsync(fixture.Tokens.GenerateMachineTokens(fixture.App).AccessToken)).Succeeded);
        Assert.False(fixture.Tokens.TryValidateAccessToken(pair.AccessToken, out _, out _));
        Assert.False((await fixture.AuthenticateAsync(pair.AccessToken + "invalid")).Succeeded);
    }

    [Fact]
    public async Task Revocation_DisableVersionAndAdmissionAreCheckedOnEveryRequest()
    {
        using var fixture = await Fixture.CreateAsync();
        var token = fixture.Tokens.GenerateUserTokens(fixture.App, fixture.User.Id, 7).AccessToken;
        Assert.True((await fixture.AuthenticateAsync(token)).Succeeded);
        fixture.Revoked = true;
        Assert.False((await fixture.AuthenticateAsync(token)).Succeeded);
        fixture.Revoked = false;
        fixture.User.AuthVersion++;
        await fixture.Db.Context.SaveChangesAsync();
        Assert.False((await fixture.AuthenticateAsync(token)).Succeeded);
        fixture.User.AuthVersion = 7;
        fixture.User.IsDisable = true;
        await fixture.Db.Context.SaveChangesAsync();
        Assert.False((await fixture.AuthenticateAsync(token)).Succeeded);
        fixture.User.IsDisable = false;
        fixture.App.Status = AccessAppStatus.Disabled;
        await fixture.Db.Context.SaveChangesAsync();
        Assert.False((await fixture.AuthenticateAsync(token)).Succeeded);
        fixture.App.Status = AccessAppStatus.Enabled;
        fixture.App.TeamScope = SubsystemTeamScope.SpecifiedTeams;
        await fixture.Db.Context.SaveChangesAsync();
        Assert.False((await fixture.AuthenticateAsync(token)).Succeeded);
    }

    [Fact]
    public async Task OriginMachineRouteAndSessionBindingRemainIsolated()
    {
        using var fixture = await Fixture.CreateAsync();
        var pair = fixture.Tokens.GenerateUserTokens(fixture.App, fixture.User.Id, 7);
        Assert.True((await fixture.AuthenticateAsync(pair.AccessToken, origin: "https://bi.test")).Succeeded);
        Assert.False((await fixture.AuthenticateAsync(pair.AccessToken, origin: "https://other.test")).Succeeded);
        Assert.False((await fixture.AuthenticateAsync(pair.AccessToken, path: "/api/subsys/system/users")).Succeeded);
        Assert.True((await fixture.AuthenticateAsync(pair.AccessToken, path: "/hub/subsys-notifications")).Succeeded);
        var sid = fixture.Tokens.ValidateUserToken(pair.AccessToken)!.FindFirst(SubsystemAuthDefaults.ClaimSessionId)!.Value;
        Assert.Equal(sid, fixture.Tokens.ValidateUserToken(pair.RefreshToken, true)!.FindFirst(SubsystemAuthDefaults.ClaimSessionId)!.Value);
        var refreshed = fixture.Tokens.GenerateUserTokens(fixture.App, fixture.User.Id, 7, Guid.ParseExact(sid, "N"));
        Assert.Equal(sid, fixture.Tokens.ValidateUserToken(refreshed.AccessToken)!.FindFirst(SubsystemAuthDefaults.ClaimSessionId)!.Value);
    }

    private sealed class Fixture : IDisposable
    {
        public TestSqliteContext Db { get; } = TestSqliteContext.Create();
        private RSA Key { get; } = RSA.Create(2048);
        public SubsystemTokenProvider Tokens { get; private set; } = null!;
        public AccessAppEntity App { get; private set; } = null!;
        public UserEntity User { get; private set; } = null!;
        public bool Revoked { get; set; }

        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture();
            fixture.User = new UserEntity { Id = (long)int.MaxValue + 42, UserName = "delegate", NickName = "", Email = "",
                Password = "", PasswordSalt = "", Phone = "", AvatarPath = "", AuthVersion = 7 };
            fixture.Db.Context.Users.Add(fixture.User);
            TestSeeds.SeedTeam(fixture.Db.Context, 10);
            fixture.Db.Context.TeamUsers.Add(new TeamUserEntity { TeamId = 10, UserId = fixture.User.Id });
            fixture.App = await TestSeeds.SeedSubsysAppAsync(fixture.Db.Context, "delegate-test", callback: "https://bi.test/sso/callback");
            await fixture.Db.Context.SaveChangesAsync();
            var rsa = new Mock<IRsaProvider>();
            rsa.Setup(x => x.GetPrivateRsa()).Returns(fixture.Key);
            rsa.Setup(x => x.GetRsaSecurityKey()).Returns(new RsaSecurityKey(fixture.Key));
            fixture.Tokens = new SubsystemTokenProvider(rsa.Object, new SystemOptions { Server = "https://moai.test", Storage = new SystemOptionStorage() });
            return fixture;
        }

        public async Task<AuthenticateResult> AuthenticateAsync(string token, string path = "/api/account/userinfo", string? origin = null)
        {
            var database = new Mock<IDatabase>();
            database.Setup(x => x.KeyExistsAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>())).ReturnsAsync(() => Revoked);
            var redis = new Mock<IRedisDatabase>();
            redis.SetupGet(x => x.Database).Returns(database.Object);
            var options = new Mock<IOptionsMonitor<AuthenticationSchemeOptions>>();
            options.Setup(x => x.Get(It.IsAny<string>())).Returns(new AuthenticationSchemeOptions());
            var handler = new SubsystemUserAuthenticationHandler(options.Object, NullLoggerFactory.Instance, UrlEncoder.Default,
                Tokens, new SubsysUserNotificationAccess(Db.Context), new SubsystemUserSessions(redis.Object), Db.Context);
            var context = new DefaultHttpContext();
            context.Request.Path = path;
            context.Request.Headers.Authorization = "Bearer " + token;
            if (origin != null) context.Request.Headers.Origin = origin;
            await handler.InitializeAsync(new AuthenticationScheme(SubsystemAuthDefaults.UserScheme, null,
                typeof(SubsystemUserAuthenticationHandler)), context);
            return await handler.AuthenticateAsync();
        }

        public void Dispose() { Db.Dispose(); Key.Dispose(); }
    }
}

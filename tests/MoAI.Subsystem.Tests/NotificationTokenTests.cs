using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using MoAI.Infra;
using MoAI.Infra.Services;
using MoAI.Subsystem.Services;
using Moq;
using Xunit;

namespace MoAI.Subsystem.Tests;

public class NotificationTokenTests
{
    [Fact]
    public async Task Issue_RequiresOriginalDelegationAndCurrentVersion()
    {
        using var db = TestSqliteContext.Create();
        db.Context.Users.Add(new MoAI.Database.Entities.UserEntity
        {
            Id = 1, UserName = "notification-user", Email = "", Password = "", PasswordSalt = "",
            NickName = "", AvatarPath = "", Phone = "", AuthVersion = 7,
        });
        TestSeeds.SeedTeam(db.Context, 10);
        db.Context.TeamUsers.Add(new MoAI.Database.Entities.TeamUserEntity { TeamId = 10, UserId = 1 });
        var app = await TestSeeds.SeedSubsysAppAsync(db.Context, "notification-test", callback: "https://bi.test/sso/callback");
        using var key = RSA.Create(2048);
        var rsa = new Mock<IRsaProvider>();
        rsa.Setup(x => x.GetPrivateRsa()).Returns(key);
        rsa.Setup(x => x.GetRsaSecurityKey()).Returns(new RsaSecurityKey(key));
        var tokens = new SubsysNotificationTokenProvider(rsa.Object, new SystemOptions { Server = "https://moai.test", Storage = new MoAI.Infra.SystemOptionStorage() });
        var delegation = new MoAI.Subsystem.Core.Services.SubsystemTokenProvider(rsa.Object,
            new SystemOptions { Server = "https://moai.test", Storage = new MoAI.Infra.SystemOptionStorage() });
        var handler = new MoAI.Subsystem.Handlers.CreateNotificationTokenCommandHandler(delegation, new SubsysUserNotificationAccess(db.Context), tokens);
        var proof = delegation.GenerateUserTokens(app, 1, 7);
        var result = await handler.Handle(new MoAI.Subsystem.Commands.CreateNotificationTokenCommand { SubsystemId = app.Id, DelegationToken = proof.RefreshToken }, default);
        Assert.NotNull(tokens.Validate(result.Token, out _));
        await Assert.ThrowsAsync<MoAI.Infra.Exceptions.BusinessException>(async () => await handler.Handle(
            new MoAI.Subsystem.Commands.CreateNotificationTokenCommand { SubsystemId = Guid.CreateVersion7(), DelegationToken = proof.RefreshToken }, default));
        await Assert.ThrowsAsync<MoAI.Infra.Exceptions.BusinessException>(async () => await handler.Handle(
            new MoAI.Subsystem.Commands.CreateNotificationTokenCommand { SubsystemId = app.Id, DelegationToken = proof.AccessToken }, default));
        var user = db.Context.Users.Single(x => x.Id == 1);
        user.AuthVersion = 8;
        await db.Context.SaveChangesAsync();
        await Assert.ThrowsAsync<MoAI.Infra.Exceptions.BusinessException>(async () => await handler.Handle(
            new MoAI.Subsystem.Commands.CreateNotificationTokenCommand { SubsystemId = app.Id, DelegationToken = proof.RefreshToken }, default));
    }

    [Fact]
    public void Token_IsShortLivedBoundAndIsolated()
    {
        using var key = RSA.Create(2048);
        var rsa = new Mock<IRsaProvider>();
        rsa.Setup(x => x.GetPrivateRsa()).Returns(key);
        rsa.Setup(x => x.GetRsaSecurityKey()).Returns(new RsaSecurityKey(key));
        var provider = new SubsysNotificationTokenProvider(rsa.Object, new SystemOptions { Server = "https://moai.test", Storage = new MoAI.Infra.SystemOptionStorage() });
        var app = Guid.CreateVersion7();
        var token = provider.Issue(app, 42, 7);
        var principal = provider.Validate(token.Token, out var expires);
        Assert.NotNull(principal);
        Assert.Equal("42", principal!.FindFirst("sub")!.Value);
        Assert.Equal(app.ToString("N"), principal.FindFirst(SubsysNotificationTokenProvider.AppClaim)!.Value);
        Assert.Equal(token.ExpiresAt, expires);
        Assert.InRange((expires - DateTimeOffset.UtcNow).TotalSeconds, 295, 300);
        Assert.Null(provider.Validate(token.Token + "invalid", out _));

        string Foreign(string audience, string type, DateTime expiration)
        {
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = "https://moai.test", Audience = audience,
                Subject = new ClaimsIdentity([new Claim("sub", "42"), new Claim("token_type", type)]),
                Expires = expiration,
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(key), SecurityAlgorithms.RsaSha256),
                TokenType = type,
            }));
        }
        Assert.Null(provider.Validate(Foreign("https://moai.test", "access_token", DateTime.UtcNow.AddMinutes(5)), out _));
        Assert.Null(provider.Validate(Foreign("https://moai.test|subsystem", "access_token", DateTime.UtcNow.AddMinutes(5)), out _));
        Assert.Null(provider.Validate(Foreign("https://moai.test|notification", "refresh_token", DateTime.UtcNow.AddMinutes(5)), out _));
        var handler = new JwtSecurityTokenHandler();
        var expired = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "https://moai.test", Audience = "https://moai.test|notification",
            NotBefore = DateTime.UtcNow.AddMinutes(-10), Expires = DateTime.UtcNow.AddMinutes(-1),
            Subject = new ClaimsIdentity([new Claim("token_type", SubsysNotificationTokenProvider.TokenType)]),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key), SecurityAlgorithms.RsaSha256),
            TokenType = SubsysNotificationTokenProvider.TokenType,
        });
        Assert.Null(provider.Validate(handler.WriteToken(expired), out _));
    }
}

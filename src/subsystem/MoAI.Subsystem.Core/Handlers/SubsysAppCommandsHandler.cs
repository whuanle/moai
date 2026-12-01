using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Infra.Events;
using MoAI.Infra.Exceptions;
using MoAI.Infra.Models;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Commands.Responses;
using MoAI.Subsystem.Core.Services;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="CreateSubsysAppCommand"/>
/// </summary>
public class CreateSubsysAppCommandHandler : IRequestHandler<CreateSubsysAppCommand, CreateSubsysAppCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemSecretCipher _secretCipher;
    private readonly ISubsystemAppIdCodec _appIdCodec;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateSubsysAppCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="secretCipher">密钥可逆加密服务.</param>
    /// <param name="appIdCodec">结构化 appid 编解码服务.</param>
    public CreateSubsysAppCommandHandler(DatabaseContext databaseContext, ISubsystemSecretCipher secretCipher, ISubsystemAppIdCodec appIdCodec)
    {
        _databaseContext = databaseContext;
        _secretCipher = secretCipher;
        _appIdCodec = appIdCodec;
    }

    /// <inheritdoc/>
    public async ValueTask<CreateSubsysAppCommandResponse> Handle(CreateSubsysAppCommand request, CancellationToken cancellationToken)
    {
        bool isSubsystem = request.AppType == AccessAppType.Subsystem;
        var entityId = Guid.CreateVersion7();

        // 子系统 appid 自填且不可修改，先查重；应用接入 appid 自动生成（moai-sa- 前缀）
        string key;
        if (isSubsystem)
        {
            var keyExists = await _databaseContext.AccessApps.AnyAsync(x => x.Key == request.Key, cancellationToken);
            if (keyExists)
            {
                throw new BusinessException($"接入标识 {request.Key} 已存在.") { StatusCode = 409 };
            }

            key = request.Key;
        }
        else
        {
            // 结构化 appid：编码实体 Id + HMAC 绑定（本地防伪造，公网扫描不打库）
            key = _appIdCodec.New(entityId);
        }

        var teamIds = await SubsystemTeamsGuard.NormalizeAsync(request.TeamScope, request.TeamIds, _databaseContext, cancellationToken);
        var avatarPath = await SubsysAvatarGuard.NormalizeAsync(request.AvatarPath, _databaseContext, cancellationToken);

        // 基地址规范化落库（非空时校验已保证合法，防御性兜底；空=暂不开放登录接入）
        string baseUrl = string.Empty;
        if (isSubsystem && !string.IsNullOrEmpty(request.BaseUrl))
        {
            if (!SubsystemBaseUrl.TryNormalize(request.BaseUrl, out var normalizedBaseUrl))
            {
                throw new BusinessException("子系统地址须为 http(s) 根地址，不含路径、参数、锚点与账号信息.") { StatusCode = 400 };
            }

            baseUrl = normalizedBaseUrl;
        }

        // 密钥以 AES 可逆密文落库（v2: 前缀，可随时回显），列表只回显掩码；系统级接入全量访问协作面
        var secret = _secretCipher.NewSecret();

        var entity = new AccessAppEntity
        {
            Id = entityId,
            Level = AccessAppLevel.System,
            AppType = request.AppType,
            TeamId = 0,
            Name = request.Name,
            Description = request.Description ?? string.Empty,
            Key = key,
            KeyPrefix = key[..Math.Min(key.Length, SubsystemAuthDefaults.KeyPrefixLength)],
            Secret = _secretCipher.EncryptForStorage(secret),
            SecretSalt = string.Empty,
            SecretMask = _secretCipher.Mask(secret),
            Status = AccessAppStatus.Enabled,
            TeamScope = isSubsystem ? request.TeamScope : SubsystemTeamScope.AllTeams,
            BaseUrl = baseUrl,
            AvatarPath = avatarPath,
            Scopes = SubsystemScopeGuard.Normalize(request.Scopes),
        };
        await _databaseContext.AccessApps.AddAsync(entity, cancellationToken);

        if (isSubsystem)
        {
            foreach (var teamId in teamIds)
            {
                _databaseContext.SubsystemTeamAuths.Add(new SubsystemTeamAuthEntity
                {
                    Id = Guid.CreateVersion7(),
                    SubsystemId = entity.Id,
                    TeamId = teamId,
                });
            }
        }

        await _databaseContext.SaveChangesAsync(cancellationToken);
        return new CreateSubsysAppCommandResponse
        {
            Id = entity.Id,
            Name = entity.Name,
            AppType = entity.AppType,
            Key = key,
            SecretMask = entity.SecretMask,
            KeyPrefix = entity.KeyPrefix,
        };
    }
}

/// <summary>
/// <inheritdoc cref="UpdateSubsysAppCommand"/>
/// </summary>
public class UpdateSubsysAppCommandHandler : IRequestHandler<UpdateSubsysAppCommand, EmptyCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemOnlineService _onlineService;
    private readonly IAccessEventPublisher _eventPublisher;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateSubsysAppCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="onlineService">在线在场服务.</param>
    /// <param name="eventPublisher">接入事件发布器.</param>
    public UpdateSubsysAppCommandHandler(DatabaseContext databaseContext, ISubsystemOnlineService onlineService, IAccessEventPublisher eventPublisher)
    {
        _databaseContext = databaseContext;
        _onlineService = onlineService;
        _eventPublisher = eventPublisher;
    }

    /// <inheritdoc/>
    public async ValueTask<EmptyCommandResponse> Handle(UpdateSubsysAppCommand request, CancellationToken cancellationToken)
    {
        var app = await _databaseContext.AccessApps
            .Where(x => x.Level == AccessAppLevel.System)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new BusinessException("接入不存在.") { StatusCode = 404 };

        var oldName = app.Name;
        var oldDescription = app.Description;
        var oldStatus = app.Status;
        var oldAvatar = app.AvatarPath;
        var oldBaseUrl = app.BaseUrl;
        var oldTeamScope = app.TeamScope;
        var teamAuthChanged = false;
        IReadOnlyList<int>? grantedTeamIds = null;
        string? grantedTeamScope = null;

        app.Name = request.Name;
        app.Description = request.Description ?? string.Empty;
        app.Status = request.Status;

        // 头像 null=不修改（状态切换等调用不带该字段不受影响），非空=校验文件后替换
        if (!string.IsNullOrEmpty(request.AvatarPath))
        {
            app.AvatarPath = await SubsysAvatarGuard.NormalizeAsync(request.AvatarPath, _databaseContext, cancellationToken);
        }

        // 服务间调用范围：null=保持不变；空数组=全量放行（显式归一）
        if (request.Scopes != null)
        {
            app.Scopes = SubsystemScopeGuard.Normalize(request.Scopes);
        }

        if (app.AppType == AccessAppType.Subsystem)
        {
            var teamIds = await SubsystemTeamsGuard.NormalizeAsync(request.TeamScope, request.TeamIds, _databaseContext, cancellationToken);
            app.TeamScope = request.TeamScope;

            // 基地址空=不修改，非空=覆盖；回调地址由服务端按固定路径拼接
            if (!string.IsNullOrEmpty(request.BaseUrl))
            {
                if (!SubsystemBaseUrl.TryNormalize(request.BaseUrl, out var normalizedBaseUrl))
                {
                    throw new BusinessException("子系统地址须为 http(s) 根地址，不含路径、参数、锚点与账号信息.") { StatusCode = 400 };
                }

                app.BaseUrl = normalizedBaseUrl;
            }

            grantedTeamIds = teamIds;
            grantedTeamScope = request.TeamScope == SubsystemTeamScope.AllTeams ? "allTeams" : "specifiedTeams";

            // 授权团队列表整体覆盖：全员范围清空，指定范围按差集增删
            var existingAuths = await _databaseContext.SubsystemTeamAuths
                .Where(x => x.SubsystemId == app.Id)
                .ToListAsync(cancellationToken);
            var removeAuths = request.TeamScope == SubsystemTeamScope.AllTeams
                ? existingAuths
                : existingAuths.Where(x => !teamIds.Contains(x.TeamId)).ToList();
            _databaseContext.SubsystemTeamAuths.RemoveRange(removeAuths);

            var addTeamIds = teamIds.Where(id => existingAuths.All(x => x.TeamId != id)).ToList();
            foreach (var teamId in addTeamIds)
            {
                _databaseContext.SubsystemTeamAuths.Add(new SubsystemTeamAuthEntity
                {
                    Id = Guid.CreateVersion7(),
                    SubsystemId = app.Id,
                    TeamId = teamId,
                });
            }

            teamAuthChanged = oldTeamScope != request.TeamScope || removeAuths.Count > 0 || addTeamIds.Count > 0;
        }

        await _databaseContext.SaveChangesAsync(cancellationToken);

        var fields = new List<string>();
        if (oldName != app.Name)
        {
            fields.Add("name");
        }

        if (oldDescription != app.Description)
        {
            fields.Add("description");
        }

        if (oldAvatar != app.AvatarPath)
        {
            fields.Add("avatar");
        }

        if (oldBaseUrl != app.BaseUrl)
        {
            fields.Add("baseUrl");
        }

        if (fields.Count > 0)
        {
            await _eventPublisher.PublishAccessAppUpdatedAsync(app.Id, fields, cancellationToken);
        }

        if (oldStatus != app.Status)
        {
            await _eventPublisher.PublishAccessAppStatusChangedAsync(app.Id, app.Status == AccessAppStatus.Enabled, cancellationToken);
        }

        if (teamAuthChanged)
        {
            await _eventPublisher.PublishAccessAppGrantsChangedAsync(app.Id, "teams", grantedTeamIds, null, grantedTeamScope, cancellationToken);
        }

        // 停用即时生效：清除在线在场集合，机器面调用随中间件实时校验一并拒绝
        if (request.Status == AccessAppStatus.Disabled)
        {
            await _onlineService.RemoveAsync(app.Id);
        }

        return EmptyCommandResponse.Default;
    }
}

/// <summary>
/// <inheritdoc cref="ResetSubsysAppSecretCommand"/>
/// </summary>
public class ResetSubsysAppSecretCommandHandler : IRequestHandler<ResetSubsysAppSecretCommand, ResetSubsysAppSecretCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemSecretCipher _secretCipher;
    private readonly ISubsysTokenRateLimiter _rateLimiter;
    private readonly IAccessEventPublisher _eventPublisher;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetSubsysAppSecretCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="secretCipher">密钥可逆加密服务.</param>
    /// <param name="rateLimiter">换取限流服务.</param>
    /// <param name="eventPublisher">接入事件发布器.</param>
    public ResetSubsysAppSecretCommandHandler(DatabaseContext databaseContext, ISubsystemSecretCipher secretCipher, ISubsysTokenRateLimiter rateLimiter, IAccessEventPublisher eventPublisher)
    {
        _databaseContext = databaseContext;
        _secretCipher = secretCipher;
        _rateLimiter = rateLimiter;
        _eventPublisher = eventPublisher;
    }

    /// <inheritdoc/>
    public async ValueTask<ResetSubsysAppSecretCommandResponse> Handle(ResetSubsysAppSecretCommand request, CancellationToken cancellationToken)
    {
        var app = await _databaseContext.AccessApps
            .Where(x => x.Level == AccessAppLevel.System)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new BusinessException("接入不存在.") { StatusCode = 404 };

        // 新密钥 AES 可逆密文落库（转为 v2 可回显格式），旧密钥立即失效；已签发的短时 access token 依赖回库实时校验，停用/删除即时拒绝
        var secret = _secretCipher.NewSecret();
        app.Secret = _secretCipher.EncryptForStorage(secret);
        app.SecretSalt = string.Empty;
        app.SecretMask = _secretCipher.Mask(secret);
        await _databaseContext.SaveChangesAsync(cancellationToken);

        // 新密钥换取不被旧失败计数误伤（清限流窗口）
        await _rateLimiter.ResetAllAsync();
        await _eventPublisher.PublishAccessAppSecretResetAsync(app.Id, cancellationToken);
        return new ResetSubsysAppSecretCommandResponse { SecretMask = app.SecretMask };
    }
}

/// <summary>
/// <inheritdoc cref="DeleteSubsysAppCommand"/>
/// </summary>
public class DeleteSubsysAppCommandHandler : IRequestHandler<DeleteSubsysAppCommand, EmptyCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemOnlineService _onlineService;
    private readonly ISubsysTokenRateLimiter _rateLimiter;
    private readonly IAccessEventPublisher _eventPublisher;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteSubsysAppCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="onlineService">在线在场服务.</param>
    /// <param name="rateLimiter">换取限流服务.</param>
    /// <param name="eventPublisher">接入事件发布器.</param>
    public DeleteSubsysAppCommandHandler(DatabaseContext databaseContext, ISubsystemOnlineService onlineService, ISubsysTokenRateLimiter rateLimiter, IAccessEventPublisher eventPublisher)
    {
        _databaseContext = databaseContext;
        _onlineService = onlineService;
        _rateLimiter = rateLimiter;
        _eventPublisher = eventPublisher;
    }

    /// <inheritdoc/>
    public async ValueTask<EmptyCommandResponse> Handle(DeleteSubsysAppCommand request, CancellationToken cancellationToken)
    {
        var app = await _databaseContext.AccessApps
            .Where(x => x.Level == AccessAppLevel.System)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);
        if (app == null)
        {
            return EmptyCommandResponse.Default;
        }

        // 软删除后 appid 释放（唯一索引按 (key, is_deleted)），密钥与已签发 token 立即失效
        await _databaseContext.SoftDeleteAsync(_databaseContext.AccessApps.Where(x => x.Id == app.Id));

        var auths = await _databaseContext.SubsystemTeamAuths
            .Where(x => x.SubsystemId == app.Id)
            .ToListAsync(cancellationToken);
        _databaseContext.SubsystemTeamAuths.RemoveRange(auths);

        await _databaseContext.SaveChangesAsync(cancellationToken);
        await _onlineService.RemoveAsync(app.Id);
        // 同名 appid 重建不被残留限流计数误伤
        await _rateLimiter.ResetAllAsync();
        await _eventPublisher.PublishAccessAppDeletedAsync(app.Id, cancellationToken);
        return EmptyCommandResponse.Default;
    }
}

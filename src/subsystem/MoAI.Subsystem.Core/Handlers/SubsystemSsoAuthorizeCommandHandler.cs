using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.Database;
using MoAI.Database.Enums;
using MoAI.Infra.Exceptions;
using MoAI.Org.Services;
using MoAI.Subsystem.Commands;
using MoAI.Subsystem.Core.Services;
using MoAI.Subsystem.Services;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="SubsystemSsoAuthorizeCommand"/>
/// </summary>
public class SubsystemSsoAuthorizeCommandHandler : IRequestHandler<SubsystemSsoAuthorizeCommand, SubsystemSsoAuthorizeCommandResponse>
{
    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemSsoCodeStore _codeStore;
    private readonly IOrgGrantService _orgGrantService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemSsoAuthorizeCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    /// <param name="codeStore">委托码存储.</param>
    /// <param name="orgGrantService">统一组织授权领域服务.</param>
    public SubsystemSsoAuthorizeCommandHandler(DatabaseContext databaseContext, ISubsystemSsoCodeStore codeStore, IOrgGrantService orgGrantService)
    {
        _databaseContext = databaseContext;
        _codeStore = codeStore;
        _orgGrantService = orgGrantService;
    }

    /// <inheritdoc/>
    public async ValueTask<SubsystemSsoAuthorizeCommandResponse> Handle(SubsystemSsoAuthorizeCommand request, CancellationToken cancellationToken)
    {
        var subsystem = await _databaseContext.AccessApps
            .Where(x => x.Level == AccessAppLevel.System && x.AppType == AccessAppType.Subsystem)
            .FirstOrDefaultAsync(x => x.Key == request.SubsystemKey, cancellationToken);
        if (subsystem == null)
        {
            throw new BusinessException("子系统不存在.") { StatusCode = 404 };
        }

        if (subsystem.Status == AccessAppStatus.Disabled)
        {
            throw new BusinessException("子系统已停用.") { StatusCode = 403 };
        }

        // 回跳地址 = 注册基地址 + 协议固定路径 /sso/callback，服务端拼接（不接受子系统自带回调，防套层）；
        // 存量未迁移行回退解析 callback_urls 首项 origin
        var baseUrl = SubsystemBaseUrl.GetEffective(subsystem.BaseUrl, subsystem.CallbackUrls);
        if (baseUrl.Length == 0)
        {
            throw new BusinessException("该子系统未配置子系统地址，暂不支持委托登录.") { StatusCode = 403 };
        }

        // 授权门禁：团队维度与组织维度任一命中即放通（并集），与 SSO 预检共用同一判定规则
        var allowed = await SubsystemSsoAccessRules.IsUserAllowedAsync(_databaseContext, _orgGrantService, subsystem, request.ContextUserId, cancellationToken);
        if (!allowed)
        {
            throw new BusinessException(subsystem.TeamScope == SubsystemTeamScope.SpecifiedTeams
                ? "你所在的团队或组织未获授权使用该子系统."
                : "你尚未加入任何团队，也未获得组织授权，无法使用该子系统.") { StatusCode = 403 };
        }

        var code = await _codeStore.CreateAsync(subsystem.Id, request.ContextUserId);
        return new SubsystemSsoAuthorizeCommandResponse
        {
            Code = code,
            CallbackUrl = SubsystemBaseUrl.BuildCallbackUrl(baseUrl),
            Name = subsystem.Name,
        };
    }
}

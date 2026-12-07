using Mediator;
using Microsoft.EntityFrameworkCore;
using MoAI.AIChannel.Queries;
using MoAI.AIChannel.Queries.Responses;
using MoAI.Database;

namespace MoAI.AIChannel.Queries;

/// <summary>
/// <inheritdoc cref="QuerySystemModelsCommand"/>
/// </summary>
public class QuerySystemModelsCommandHandler : IRequestHandler<QuerySystemModelsCommand, QuerySystemModelsCommandResponse>
{
    private readonly DatabaseContext _databaseContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="QuerySystemModelsCommandHandler"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文.</param>
    public QuerySystemModelsCommandHandler(DatabaseContext databaseContext)
    {
        _databaseContext = databaseContext;
    }

    /// <inheritdoc/>
    public async ValueTask<QuerySystemModelsCommandResponse> Handle(QuerySystemModelsCommand request, CancellationToken cancellationToken)
    {
        // 系统协作面口径：模型与渠道均启用即返回（系统渠道 + 团队渠道都列出，IsTeamChannel 标记来源），
        // 不做团队级可见性裁剪（任一系统级接入全量可用）；系统渠道排前，同名 model_id 去重保留系统渠道一条.
        // teamId>0 时按「团队可用」口径过滤：团队自有渠道 ∪ 公开模型 ∪ 授权模型
        // （与网关 AiModelResolver.ResolveByIdAsync 解析口径一致，供子系统做团队级模型选择）.
        var models = await (from m in _databaseContext.AiModels
                            join c in _databaseContext.AiChannels on m.ChannelId equals c.Id
                            where m.Enabled && c.Enabled
                            orderby c.TeamId == 0 ? 0 : 1, m.ModelId, m.Id
                            select new { m, c }).ToListAsync(cancellationToken);

        List<Guid> authorizedModelIds = [];
        if (request.TeamId > 0)
        {
            authorizedModelIds = await _databaseContext.AiModelAuthorizations
                .AsNoTracking()
                .Where(x => x.TeamId == request.TeamId)
                .Select(x => x.AiModelId)
                .ToListAsync(cancellationToken);
            models = models.Where(x => x.c.TeamId == request.TeamId || x.m.IsPublic || authorizedModelIds.Contains(x.m.Id)).ToList();
        }

        var items = models
            .GroupBy(x => x.m.ModelId, StringComparer.Ordinal)
            .Select(g => g.First())
            .Select(x => new SystemModelItem
            {
                AiModelId = x.m.Id,
                Name = x.m.Name,
                ModelId = x.m.ModelId,
                ChannelName = x.c.Name,
                ProviderKey = x.c.ProviderKey,
                ModelKind = x.m.ModelKind,
                SupportsVision = x.m.SupportsVision,
                SupportsToolCall = x.m.SupportsToolCall,
                SupportsReasoning = x.m.SupportsReasoning,
                IsTeamChannel = x.c.TeamId != 0,
            })
            .ToList();

        return new QuerySystemModelsCommandResponse { Items = items };
    }
}

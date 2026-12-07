using System.ClientModel;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using MoAI.AI.Services;
using MoAI.AIChannel.Services;
using MoAI.Database;
using MoAI.Database.Entities;
using MoAI.Database.Enums;
using MoAI.Subsystem.Models;
using MoAI.Subsystem.Services;
using StackExchange.Redis.Extensions.Core.Abstractions;

namespace MoAI.AI.SubsysGateway;

/// <summary>
/// 子系统 AG-UI 面守卫：团队范围门禁 + 每接入固定窗口限流（与 Responses 网关同口径）.
/// </summary>
public static class SubsysGatewayGuards
{
    /// <summary>每接入每分钟请求预算（固定窗口）.</summary>
    private const int RateLimitPerMinute = 120;

    /// <summary>缺省团队头为系统资源模式；显式团队头必须是正整数，不能降级为系统权限.</summary>
    public static bool TryGetTeamId(IHeaderDictionary headers, out int teamId)
    {
        teamId = 0;
        return !headers.ContainsKey("X-Moai-Team-Id")
            || (int.TryParse(headers["X-Moai-Team-Id"].ToString(), out teamId) && teamId > 0);
    }

    /// <summary>系统机器面按全量目录解析启用模型；团队模式沿用团队可见性解析器.</summary>
    public static async Task<(AiModelEntity Model, AiChannelEntity Channel)?> ResolveModelAsync(
        DatabaseContext databaseContext, IAiModelResolver modelResolver,
        Guid modelId, int teamId, CancellationToken cancellationToken)
    {
        if (teamId > 0)
        {
            return await modelResolver.ResolveByIdAsync(modelId, teamId, cancellationToken).ConfigureAwait(false);
        }

        var pair = await (from model in databaseContext.AiModels.AsNoTracking()
                          join channel in databaseContext.AiChannels.AsNoTracking() on model.ChannelId equals channel.Id
                          where model.Id == modelId && model.Enabled && channel.Enabled
                          select new { Model = model, Channel = channel }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return pair == null ? null : (pair.Model, pair.Channel);
    }

    /// <summary>
    /// 团队范围门禁：TeamScope=全员放行；指定团队查授权表.
    /// </summary>
    public static async Task<bool> IsTeamAuthorizedAsync(DatabaseContext databaseContext, Guid accessAppId, int teamId, CancellationToken cancellationToken)
    {
        var app = await databaseContext.AccessApps
            .AsNoTracking()
            .Where(x => x.Id == accessAppId)
            .Select(x => new { x.TeamScope })
            .FirstOrDefaultAsync(cancellationToken);
        if (app == null)
        {
            return false;
        }

        if (app.TeamScope == SubsystemTeamScope.AllTeams)
        {
            return true;
        }

        return await databaseContext.SubsystemTeamAuths
            .AsNoTracking()
            .AnyAsync(x => x.SubsystemId == accessAppId && x.TeamId == teamId, cancellationToken);
    }

    /// <summary>
    /// 每接入固定窗口（60s）请求预算：Redis INCR + EXPIRE.
    /// </summary>
    public static async Task<bool> TryAcquireRateBudgetAsync(IRedisDatabase redisDatabase, Guid accessAppId, CancellationToken cancellationToken)
    {
        var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var key = $"subsysgw:rl:{accessAppId:N}:{window}";
        var database = redisDatabase.Database;
        var count = await database.StringIncrementAsync(key);
        if (count == 1)
        {
            await database.KeyExpireAsync(key, TimeSpan.FromSeconds(120));
        }

        return count <= RateLimitPerMinute;
    }

    /// <summary>
    /// 序列化消息取证（失败排查：角色 + 内容类型 + 文本预览）.
    /// </summary>
    public static string DescribeMessages(IEnumerable<ChatMessage> messages)
    {
        var builder = new StringBuilder();
        foreach (var message in messages)
        {
            var parts = string.Join("+", message.Contents.Select(c => c.GetType().Name.Replace("Content", string.Empty)));
            var preview = message.Text is { Length: > 0 } t ? (t.Length > 80 ? t[..80] : t) : string.Empty;
            builder.AppendLine($"role={message.Role.Value} parts={parts} text={preview}");
        }

        return builder.ToString();
    }
}

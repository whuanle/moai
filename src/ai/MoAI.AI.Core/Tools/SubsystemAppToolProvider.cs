using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Maomi;
using Microsoft.EntityFrameworkCore;
using MoAI.App.Models;
using MoAI.Database;
using MoAI.Subsystem.Services;

namespace MoAI.AI.Services;

/// <summary>
/// 子系统能力工具提供者：把应用绑定的子系统能力工具（app_agent_config.subsystem_tools）
/// 装配为 Kind=subsystem 的 <see cref="AppTool"/>——元数据来自子系统开放面能力清单（探测缓存），
/// 调用经 <see cref="SubsystemMcpCallService"/> 走开放面 MCP endpoint（自签 mesh token 鉴权）.
/// 子系统离线时静默降级（不产出其工具，不影响其余工具），工具名按 {子系统名}_{工具名} 防跨子系统冲突.
/// </summary>
[InjectOnScoped]
public class SubsystemAppToolProvider : IAppToolProvider
{
    /// <inheritdoc/>
    public int Order => 15;

    private readonly DatabaseContext _databaseContext;
    private readonly ISubsystemCapabilityProvider _capabilityProvider;
    private readonly SubsystemMcpCallService _mcpCallService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemAppToolProvider"/> class.
    /// </summary>
    /// <param name="databaseContext">数据库上下文（取子系统基地址）.</param>
    /// <param name="capabilityProvider">子系统能力清单提供者（探测缓存）.</param>
    /// <param name="mcpCallService">子系统 MCP 调用服务.</param>
    public SubsystemAppToolProvider(DatabaseContext databaseContext, ISubsystemCapabilityProvider capabilityProvider, SubsystemMcpCallService mcpCallService)
    {
        _databaseContext = databaseContext;
        _capabilityProvider = capabilityProvider;
        _mcpCallService = mcpCallService;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AppTool>> GetToolsAsync(AppAgentBuildContext context, CancellationToken cancellationToken)
    {
        var bindings = context.SubsystemTools;
        if (bindings.Count == 0)
        {
            return [];
        }

        var subsystemIds = bindings.Select(x => x.SubsystemId).Distinct().ToList();
        var subsystems = await _databaseContext.AccessApps
            .AsNoTracking()
            .Where(x => subsystemIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Name, x.BaseUrl })
            .ToListAsync(cancellationToken);

        var tools = new List<AppTool>();
        var seenToolNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in bindings.GroupBy(x => x.SubsystemId))
        {
            var subsystemId = group.Key;
            var subsystem = subsystems.FirstOrDefault(x => x.Id == subsystemId);
            if (subsystem == null || string.IsNullOrWhiteSpace(subsystem.BaseUrl))
            {
                continue;
            }

            var fetch = await _capabilityProvider.FetchAsync(subsystemId, subsystem.BaseUrl, cancellationToken);
            if (!fetch.Online || fetch.Catalog == null)
            {
                // 子系统离线：静默跳过其工具（其余工具不受影响）
                continue;
            }

            var subsystemLabel = SanitizeToolNamePart(string.IsNullOrWhiteSpace(fetch.Catalog.Subsystem?.Name) ? subsystem.Name : fetch.Catalog.Subsystem.Name);
            var toolIndex = fetch.Catalog.Capabilities
                .SelectMany(c => c.Tools.Select(t => (CapabilityId: c.Id, Tool: t)))
                .ToDictionary(x => (x.CapabilityId, x.Tool.Name), x => x.Tool);

            foreach (var binding in group)
            {
                if (!toolIndex.TryGetValue((binding.CapabilityId, binding.Tool), out var metadata))
                {
                    // 能力/工具已被子系统下线：跳过该绑定
                    continue;
                }

                var toolName = $"{subsystemLabel}_{SanitizeToolNamePart(metadata.Name)}";
                if (!seenToolNames.Add(toolName))
                {
                    continue;
                }

                var boundBaseUrl = subsystem.BaseUrl;
                var boundToolName = metadata.Name;
                var boundTeamId = context.TeamId;
                tools.Add(new AppTool
                {
                    Name = toolName,
                    Title = string.IsNullOrWhiteSpace(metadata.Title) ? metadata.Name : metadata.Title,
                    Description = BuildDescription(subsystem.Name, fetch.Catalog.Subsystem?.Description, binding.CapabilityId, metadata),
                    Kind = MoAI.AI.AppToolApprovalContract.KindSubsystem,
                    SourceId = subsystemId,
                    ParametersExample = null,
                    ResolveParametersExampleAsync = string.IsNullOrWhiteSpace(metadata.InputSchema)
                        ? null
                        : _ => Task.FromResult<string?>(metadata.InputSchema),
                    InvokeAsync = (argumentsJson, ct) => InvokeAsync(boundBaseUrl, subsystem.Name, boundToolName, argumentsJson, boundTeamId, ct),
                });
            }
        }

        return tools;
    }

    private async Task<AppToolResult> InvokeAsync(string baseUrl, string subsystemName, string toolName, string? argumentsJson, int teamId, CancellationToken cancellationToken)
    {
        try
        {
            var output = await _mcpCallService.CallToolAsync(baseUrl, subsystemName, toolName, argumentsJson, teamId, cancellationToken);
            return AppToolResult.Ok(output);
        }
        catch (Exception ex)
        {
            return AppToolResult.Fail(ex.Message);
        }
    }

    private static string BuildDescription(string subsystemName, string? subsystemDescription, string capabilityId, Subsystem.Models.SubsystemCapabilityTool metadata)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append(subsystemName);
        builder.Append(" 子系统能力工具");
        if (!string.IsNullOrWhiteSpace(metadata.Description))
        {
            builder.Append("：").Append(metadata.Description);
        }
        else if (!string.IsNullOrWhiteSpace(metadata.Title))
        {
            builder.Append("：").Append(metadata.Title);
        }

        builder.Append($"（能力 {capabilityId}，工具 {metadata.Name}）");
        return builder.ToString();
    }

    private static string SanitizeToolNamePart(string value)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var ch in value.Trim())
        {
            builder.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
        }

        var result = builder.ToString().Trim('_');
        return result.Length == 0 ? "subsys" : result;
    }
}

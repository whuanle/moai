using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Maomi;
using Microsoft.Extensions.Logging;
using MoAI.Infra.Exceptions;
using MoAI.Subsystem.Services;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace MoAI.AI.Services;

/// <summary>
/// 子系统 MCP 工具调用服务：连子系统开放面 POST {BaseUrl}/api/open/mcp（Streamable HTTP，无状态），
/// 连接头带平台自签 mesh token（子系统按公钥验签 + capability:invoke scope 拦截），
/// 每次调用独立建连（无状态协议，token 实时取缓存）.
/// </summary>
[InjectOnScoped]
public class SubsystemMcpCallService
{
    private const string McpPath = "/api/open/mcp";

    private readonly ISubsysSelfTokenProvider _selfTokenProvider;
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsystemMcpCallService"/> class.
    /// </summary>
    /// <param name="selfTokenProvider">平台自签 mesh token.</param>
    /// <param name="loggerFactory">日志工厂.</param>
    public SubsystemMcpCallService(ISubsysSelfTokenProvider selfTokenProvider, ILoggerFactory loggerFactory)
    {
        _selfTokenProvider = selfTokenProvider;
        _loggerFactory = loggerFactory;
    }

    /// <summary>
    /// 调用子系统开放面 MCP 工具.
    /// </summary>
    /// <param name="baseUrl">子系统基地址（origin）.</param>
    /// <param name="subsystemName">子系统名称（连接标识）.</param>
    /// <param name="toolName">工具名（子系统内 MCP tool name）.</param>
    /// <param name="argumentsJson">参数 JSON 文本.</param>
    /// <param name="teamId">应用所属团队 id（X-Moai-Team-Id 头，子系统按团队出数；0=不带）.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>返回工具结果的 JSON 文本.</returns>
    public async Task<string> CallToolAsync(string baseUrl, string subsystemName, string toolName, string? argumentsJson, int teamId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new BusinessException("子系统未配置基地址.") { StatusCode = 400 };
        }

        var arguments = ParseArguments(argumentsJson);
        var headers = new Dictionary<string, string>
        {
            ["Authorization"] = $"Bearer {_selfTokenProvider.GetAccessToken()}",
        };
        if (teamId > 0)
        {
            headers["X-Moai-Team-Id"] = teamId.ToString();
        }

        await using var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(baseUrl.TrimEnd('/') + McpPath),
            Name = string.IsNullOrWhiteSpace(subsystemName) ? "MoAI" : $"MoAI-{subsystemName}",
            TransportMode = HttpTransportMode.AutoDetect,
            AdditionalHeaders = headers,
        });

        await using var client = await McpClient.CreateAsync(
            transport,
            new McpClientOptions { ClientInfo = new() { Name = "MoAI", Version = "1.0.0" } },
            loggerFactory: _loggerFactory,
            cancellationToken: cancellationToken);

        CallToolResult result;
        try
        {
            result = await client.CallToolAsync(toolName, arguments, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            throw new BusinessException($"调用子系统能力工具失败：{ex.Message}") { StatusCode = 400 };
        }

        var texts = result.Content?.OfType<TextContentBlock>().Select(x => x.Text).Where(x => !string.IsNullOrEmpty(x)).ToList() ?? [];
        var output = texts.Count > 0
            ? string.Join("\n", texts)
            : result.StructuredContent?.ToJsonString() ?? string.Empty;

        if (result.IsError == true)
        {
            throw new BusinessException(string.IsNullOrWhiteSpace(output) ? "子系统能力工具返回错误." : output) { StatusCode = 400 };
        }

        return output;
    }

    private static IReadOnlyDictionary<string, object?> ParseArguments(string? argumentsJson)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson) || argumentsJson.Trim() == "{}")
        {
            return new Dictionary<string, object?>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(argumentsJson, JsonOptions)
                ?? new Dictionary<string, object?>();
        }
        catch (JsonException)
        {
            throw new BusinessException("工具参数 JSON 解析失败.") { StatusCode = 400 };
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

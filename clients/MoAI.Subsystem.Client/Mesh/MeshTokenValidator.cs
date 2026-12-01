using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MoAI.Subsystem.Client.Mesh;

/// <summary>
/// mesh token 验签器选项.
/// </summary>
public sealed class MeshTokenValidatorOptions
{
    /// <summary>MoAI 服务地址（origin，公钥从 {Server}<see cref="MeshAuthDefaults.PublicKeyPath"/> 实时拉取）.</summary>
    public string Server { get; set; } = string.Empty;

    /// <summary>是否校验 iss/aud（默认开；公钥端点下发口径，MoAI 地址与签发地址一致时保持开启）.</summary>
    public bool ValidateIssuerAudience { get; set; } = true;
}

/// <summary>
/// mesh token 验签结果.
/// </summary>
public sealed class MeshTokenValidationResult
{
    /// <summary>是否有效.</summary>
    public bool IsValid { get; init; }

    /// <summary>失败原因（无效时非空）.</summary>
    public string? Error { get; init; }

    /// <summary>调用方上下文（有效时非空）.</summary>
    public MeshCallerContext? Caller { get; init; }
}

/// <summary>
/// mesh token 验签器：子系统开放面用。公钥惰性获取——首次验签时从 MoAI 拉取一次并缓存内存，
/// 验签失败时重拉一次再验（兜底 MoAI 换钥，keyId 变化即生效）；不做启动预取、不落盘.
/// </summary>
public interface IMeshTokenValidator
{
    /// <summary>
    /// 验签 mesh token（签名/时效/audience/typ=access_token），返回调用方上下文.
    /// </summary>
    /// <param name="token">JWT access token.</param>
    /// <param name="cancellationToken">取消令牌.</param>
    /// <returns>返回验签结果.</returns>
    Task<MeshTokenValidationResult> ValidateAsync(string token, CancellationToken cancellationToken = default);
}

/// <summary>
/// <inheritdoc cref="IMeshTokenValidator"/>
/// </summary>
public sealed class MeshTokenValidator : IMeshTokenValidator, IDisposable
{
    private readonly MeshTokenValidatorOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MeshTokenValidator> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private CachedPublicKey? _cachedKey;
    private RSA? _rsa;

    /// <summary>
    /// Initializes a new instance of the <see cref="MeshTokenValidator"/> class.
    /// </summary>
    /// <param name="options">验签选项.</param>
    /// <param name="httpClientFactory">HTTP 客户端工厂（拉公钥用）.</param>
    /// <param name="logger">日志.</param>
    public MeshTokenValidator(MeshTokenValidatorOptions options, IHttpClientFactory httpClientFactory, ILogger<MeshTokenValidator> logger)
    {
        _options = options;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<MeshTokenValidationResult> ValidateAsync(string token, CancellationToken cancellationToken = default)
    {
        var key = await GetKeyAsync(forceRefresh: false, cancellationToken);
        var result = Validate(token, key);
        if (result.IsValid)
        {
            return result;
        }

        // 换钥兜底：验签失败重拉一次公钥再验（keyId 变化即生效；仍失败按原错误返回）
        var refreshed = await GetKeyAsync(forceRefresh: true, cancellationToken);
        if (!ReferenceEquals(refreshed, key))
        {
            result = Validate(token, refreshed);
        }

        return result;
    }

    private MeshTokenValidationResult Validate(string token, CachedPublicKey key)
    {
        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var parameters = new TokenValidationParameters
        {
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(key.Rsa),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = [MeshAuthDefaults.TokenTypeAccess],
            ClockSkew = TimeSpan.Zero,
        };
        if (_options.ValidateIssuerAudience)
        {
            parameters.ValidateIssuer = true;
            parameters.ValidIssuer = key.Issuer;
            parameters.ValidateAudience = true;
            parameters.ValidAudience = key.Audience;
        }

        TokenValidationResult validation;
        try
        {
            validation = handler.ValidateTokenAsync(token, parameters).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException or FormatException)
        {
            return new MeshTokenValidationResult { IsValid = false, Error = "token 无效." };
        }

        if (!validation.IsValid)
        {
            return new MeshTokenValidationResult { IsValid = false, Error = $"token 无效（{validation.Exception?.GetType().Name}）." };
        }

        var claims = validation.ClaimsIdentity.Claims
            .GroupBy(x => x.Type, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.Last().Value, StringComparer.Ordinal);

        if (!Guid.TryParse(claims.GetValueOrDefault("sub"), out var appId) || appId == Guid.Empty)
        {
            return new MeshTokenValidationResult { IsValid = false, Error = "token 主体无效." };
        }

        var scopes = ParseScopes(claims.GetValueOrDefault(MeshAuthDefaults.ClaimScopes));
        return new MeshTokenValidationResult
        {
            IsValid = true,
            Caller = new MeshCallerContext
            {
                AccessAppId = appId,
                AppKey = claims.GetValueOrDefault(MeshAuthDefaults.ClaimAppKey, string.Empty),
                Scopes = scopes,
            },
        };
    }

    private static IReadOnlySet<string> ParseScopes(string? scopesJson)
    {
        if (string.IsNullOrWhiteSpace(scopesJson))
        {
            return new HashSet<string>();
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(scopesJson);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array)
            {
                return new HashSet<string>();
            }

            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        set.Add(value);
                    }
                }
            }

            return set;
        }
        catch (System.Text.Json.JsonException)
        {
            return new HashSet<string>();
        }
    }

    private async Task<CachedPublicKey> GetKeyAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        var cached = _cachedKey;
        if (!forceRefresh && cached != null)
        {
            return cached;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            cached = _cachedKey;
            if (!forceRefresh && cached != null)
            {
                return cached;
            }

            var (keyId, algorithm, publicKeyPem, issuer, audience) = await FetchPublicKeyAsync(cancellationToken);
            if (cached != null && cached.KeyId == keyId)
            {
                // 平台换钥探测无变化：沿用现有缓存
                return cached;
            }

            var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
            _rsa?.Dispose();
            _rsa = rsa;
            _logger.LogInformation("Mesh public key refreshed (keyId={KeyId}, algorithm={Algorithm}).", keyId, algorithm);
            _cachedKey = new CachedPublicKey(keyId, issuer, audience, rsa);
            return _cachedKey;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<(string KeyId, string Algorithm, string PublicKeyPem, string Issuer, string Audience)> FetchPublicKeyAsync(CancellationToken cancellationToken)
    {
        var server = _options.Server.TrimEnd('/');
        using var httpClient = _httpClientFactory.CreateClient("MoAI.MeshPublicKey");
        using var response = await httpClient.GetAsync(server + MeshAuthDefaults.PublicKeyPath, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await System.Text.Json.JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        return (
            root.GetProperty("keyId").GetString() ?? string.Empty,
            root.GetProperty("algorithm").GetString() ?? "RS256",
            root.GetProperty("publicKeyPem").GetString() ?? throw new InvalidOperationException("公钥为空."),
            root.TryGetProperty("issuer", out var issuer) ? issuer.GetString() ?? string.Empty : string.Empty,
            root.TryGetProperty("audience", out var audience) ? audience.GetString() ?? string.Empty : string.Empty);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _rsa?.Dispose();
        _lock.Dispose();
    }

    private sealed record CachedPublicKey(string KeyId, string Issuer, string Audience, RSA Rsa);
}

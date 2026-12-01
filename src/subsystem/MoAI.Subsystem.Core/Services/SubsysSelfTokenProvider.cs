using Maomi;
using MoAI.Database.Entities;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Core.Services;

/// <summary>
/// <inheritdoc cref="ISubsysSelfTokenProvider"/>
/// </summary>
[InjectOnSingleton]
public class SubsysSelfTokenProvider : ISubsysSelfTokenProvider
{
    /// <summary>换发提前量：token 剩余有效期低于该阈值时换发.</summary>
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(10);

    private readonly ISubsystemTokenProvider _subsystemTokenProvider;
    private readonly object _lock = new();
    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubsysSelfTokenProvider"/> class.
    /// </summary>
    /// <param name="subsystemTokenProvider">接入 token 签发服务（同一 RSA 密钥与 audience 口径）.</param>
    public SubsysSelfTokenProvider(ISubsystemTokenProvider subsystemTokenProvider)
    {
        _subsystemTokenProvider = subsystemTokenProvider;
    }

    /// <inheritdoc/>
    public string GetAccessToken()
    {
        lock (_lock)
        {
            if (_accessToken != null && DateTimeOffset.Now < _expiresAt)
            {
                return _accessToken;
            }

            // 平台自身不在接入表：以固定常量身份构造实体参与签发（scopes 空=全量，开放面按自身策略拦截）
            var (accessToken, _, expiresIn) = _subsystemTokenProvider.GenerateMachineTokens(new AccessAppEntity
            {
                Id = SubsystemSelfIdentity.AppId,
                Key = SubsystemSelfIdentity.AppKey,
                Name = SubsystemSelfIdentity.Name,
                Scopes = "[]",
            });

            _accessToken = accessToken;
            _expiresAt = DateTimeOffset.Now.AddSeconds(expiresIn) - RefreshMargin;
            return _accessToken;
        }
    }
}

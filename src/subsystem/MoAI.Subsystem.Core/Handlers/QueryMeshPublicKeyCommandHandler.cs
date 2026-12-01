using System.Security.Cryptography;
using Mediator;
using MoAI.Infra;
using MoAI.Infra.Services;
using MoAI.Subsystem.Queries;
using MoAI.Subsystem.Queries.Responses;
using MoAI.Subsystem.Services;

namespace MoAI.Subsystem.Handlers;

/// <summary>
/// <inheritdoc cref="QueryMeshPublicKeyCommand"/>
/// </summary>
public class QueryMeshPublicKeyCommandHandler : IRequestHandler<QueryMeshPublicKeyCommand, QueryMeshPublicKeyCommandResponse>
{
    private readonly IRsaProvider _rsaProvider;
    private readonly SystemOptions _systemOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryMeshPublicKeyCommandHandler"/> class.
    /// </summary>
    /// <param name="rsaProvider">RSA 密钥提供者.</param>
    /// <param name="systemOptions">系统配置（iss/aud 口径）.</param>
    public QueryMeshPublicKeyCommandHandler(IRsaProvider rsaProvider, SystemOptions systemOptions)
    {
        _rsaProvider = rsaProvider;
        _systemOptions = systemOptions;
    }

    /// <inheritdoc/>
    public ValueTask<QueryMeshPublicKeyCommandResponse> Handle(QueryMeshPublicKeyCommand request, CancellationToken cancellationToken)
    {
        var parameters = _rsaProvider.GetPrivateRsa().ExportParameters(false);
        var keyId = ComputeKeyId(parameters.Modulus);
        var response = new QueryMeshPublicKeyCommandResponse
        {
            KeyId = keyId,
            Algorithm = "RS256",
            PublicKeyPem = _rsaProvider.GetPublicKeyPem(),
            Issuer = _systemOptions.Server,
            Audience = SubsystemAuthDefaults.BuildAudience(_systemOptions.Server),
        };
        return ValueTask.FromResult(response);
    }

    /// <summary>
    /// 公钥标识：模数 SHA256 前 16 位 hex，换钥后 keyId 变化，子系统据此重拉.
    /// </summary>
    /// <param name="modulus">公钥模数.</param>
    /// <returns>返回 keyId.</returns>
    private static string ComputeKeyId(byte[]? modulus)
    {
        var modulusBytes = modulus ?? [];
        var hash = SHA256.HashData(modulusBytes);
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}

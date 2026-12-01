using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Subsystem.Queries.Responses;

namespace MoAI.Subsystem.Queries;

/// <summary>
/// 查询 MoAI mesh token 公钥（子系统开放面验签用）：匿名端点，子系统首次验签前实时拉取一次并缓存内存.
/// </summary>
public class QueryMeshPublicKeyCommand : IRequest<QueryMeshPublicKeyCommandResponse>, IModelValidator<QueryMeshPublicKeyCommand>
{
    /// <summary>预留调用方上下文（公钥为平台级，匿名端点不依赖接入身份）.</summary>
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<QueryMeshPublicKeyCommand> validate)
    {
    }
}

using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;

namespace MoAI.Subsystem.Queries;

/// <summary>
/// 机器代用户查询最小未读数，必须通过个人通知准入校验.
/// </summary>
public class QuerySubsysUnreadCommand : IRequest<SubsysUnreadResponse>, IModelValidator<QuerySubsysUnreadCommand>
{
    /// <summary>可信接入.</summary>
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <summary>MoAI 用户 id.</summary>
    public long UserId { get; set; }

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<QuerySubsysUnreadCommand> validate)
        => validate.RuleFor(x => x.UserId).GreaterThan(0);
}

/// <summary>最小未读响应，不含正文.</summary>
public class SubsysUnreadResponse
{
    /// <summary>未读数.</summary>
    public int Count { get; init; }
}

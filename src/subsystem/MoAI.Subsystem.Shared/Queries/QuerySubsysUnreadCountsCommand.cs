using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;

namespace MoAI.Subsystem.Queries;

/// <summary>批量回查当前有效订阅用户的未读数，不返回正文.</summary>
public class QuerySubsysUnreadCountsCommand : IRequest<SubsysUnreadCountsResponse>, IModelValidator<QuerySubsysUnreadCountsCommand>
{
    /// <summary>可信接入.</summary>
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <summary>MoAI 用户，最多 5000 人.</summary>
    public IReadOnlyList<long> UserIds { get; init; } = [];

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<QuerySubsysUnreadCountsCommand> validate)
    {
        validate.RuleFor(x => x.UserIds).NotNull().Must(x => x == null || x.Count <= 5000);
        validate.RuleForEach(x => x.UserIds).GreaterThan(0);
    }
}

/// <summary>仅返回获准用户；未获准用户不在结果中.</summary>
public class SubsysUnreadCountsResponse
{
    /// <summary>用户及未读数.</summary>
    public IReadOnlyList<SubsysUnreadCountItem> Items { get; init; } = [];
}

/// <summary>个人未读状态.</summary>
public class SubsysUnreadCountItem
{
    /// <summary>MoAI 用户.</summary>
    public long UserId { get; init; }

    /// <summary>未读数.</summary>
    public int Count { get; init; }
}

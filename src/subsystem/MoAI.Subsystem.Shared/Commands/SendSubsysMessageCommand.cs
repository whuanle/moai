using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Message.Models;
using MoAI.Subsystem.Models;

namespace MoAI.Subsystem.Commands;

/// <summary>
/// 系统级接入发送站内信：包含并集减排除并集，每个可用用户仅一份.
/// </summary>
public class SendSubsysMessageCommand : IRequest<SendSubsysMessageResponse>, IModelValidator<SendSubsysMessageCommand>
{
    /// <summary>
    /// 可信调用方，由 Controller 覆盖.
    /// </summary>
    [JsonIgnore]
    public Guid SubsystemId { get; set; }

    /// <summary>
    /// 标题，最长 256 字符.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// 纯文本正文，最长 4000 字符.
    /// </summary>
    public string Content { get; init; } = string.Empty;

    /// <summary>
    /// 消息类型.
    /// </summary>
    public MessageType MessageType { get; init; } = MessageType.System;

    /// <summary>
    /// 包含受众，必须显式选择.
    /// </summary>
    public SubsysMessageAudience Include { get; init; } = new();

    /// <summary>
    /// 排除受众，排除优先.
    /// </summary>
    public SubsysMessageAudience Exclude { get; init; } = new();

    /// <inheritdoc/>
    public static void Validate(AbstractValidator<SendSubsysMessageCommand> validate)
    {
        validate.RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
        validate.RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
        validate.RuleFor(x => x.MessageType).IsInEnum();
        validate.RuleFor(x => x.Include).NotNull().ChildRules(SubsysMessageAudience.Validate);
        validate.RuleFor(x => x.Exclude).NotNull().ChildRules(SubsysMessageAudience.Validate);
        validate.RuleFor(x => x.Include).Must(x => x == null || x.AllUsers
            || x.UserIds?.Count > 0 || x.TeamIds?.Count > 0 || x.Organizations?.Count > 0)
            .WithMessage("站内信包含受众不能为空.");
        validate.RuleFor(x => x.Exclude).Must(x => x == null || !x.AllUsers)
            .WithMessage("排除受众不能选择全员.");
    }
}

/// <summary>
/// 发送结果；人数为去重、排除和可用用户过滤后的实际落库人数.
/// </summary>
public class SendSubsysMessageResponse
{
    /// <summary>
    /// 收件人数，合法空集为 0.
    /// </summary>
    public int RecipientCount { get; init; }
}

using System.Text.Json.Serialization;
using FluentValidation;
using Mediator;
using MoAI.Database.Enums;
using MoAI.Notification.Models;

namespace MoAI.Notification.Commands;

/// <summary>系统级接入通知请求；身份只能由机器鉴权入口注入.</summary>
public class SubmitIntegrationNotificationCommand : IRequest<IntegrationNotificationReceipt>, IModelValidator<SubmitIntegrationNotificationCommand>
{
    [JsonIgnore]
    public Guid IntegrationId { get; set; }

    public string IdempotencyKey { get; init; } = string.Empty;
    public List<long> ChannelIds { get; init; } = [];
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public NotificationLevel Level { get; init; } = NotificationLevel.Warning;
    public List<long> TargetUserIds { get; init; } = [];
    public List<string> EmailRecipients { get; init; } = [];
    public List<string> PhoneNumbers { get; init; } = [];
    public long? TemplateId { get; init; }
    public Dictionary<string, string> TemplateVariables { get; init; } = [];

    public static void Validate(AbstractValidator<SubmitIntegrationNotificationCommand> validate)
    {
        validate.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160).Matches("^[A-Za-z0-9_.:/-]+$");
        validate.RuleFor(x => x.ChannelIds).NotNull().Must(x => x is { Count: > 0 and <= 20 } && x.All(id => id > 0) && x.Distinct().Count() == x.Count);
        validate.RuleFor(x => x.Title).NotNull().MaximumLength(200);
        validate.RuleFor(x => x.Content).NotNull().MaximumLength(4000);
        validate.RuleFor(x => x).Must(x => x.TemplateId > 0 || (!string.IsNullOrWhiteSpace(x.Title) && !string.IsNullOrWhiteSpace(x.Content)));
        validate.RuleFor(x => x.Level).IsInEnum();
        validate.RuleFor(x => x.TargetUserIds).NotNull().Must(x => x is { Count: <= 100 } && x.All(id => id > 0));
        validate.RuleFor(x => x.EmailRecipients).NotNull().Must(x => x is { Count: <= 100 } && x.All(v => !string.IsNullOrWhiteSpace(v)) && NotificationChannelConfigs.CheckEmailRecipients(x) == null);
        validate.RuleFor(x => x.PhoneNumbers).NotNull().Must(x => x is { Count: <= 100 } && x.All(v => !string.IsNullOrWhiteSpace(v)) && NotificationChannelConfigs.CheckPhoneRecipients(x) == null);
        validate.RuleFor(x => x.TemplateVariables).NotNull().Must(x => x is { Count: <= 32 } && x.All(v => v.Key.Length <= 64 && v.Value != null && v.Value.Length <= 1000));
    }
}

/// <summary>回执表示受理及实际投递状态，不将排队视为送达.</summary>
public class IntegrationNotificationReceipt
{
    public Guid Id { get; init; }
    public bool Replayed { get; init; }
    public List<IntegrationNotificationDelivery> Deliveries { get; init; } = [];
}

public class IntegrationNotificationDelivery
{
    public long ChannelId { get; init; }
    public string State { get; init; } = string.Empty;
    public int Attempts { get; init; }
    public string Result { get; init; } = string.Empty;
}

public class IntegrationNotificationChannel
{
    public long Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public NotificationChannelType Type { get; init; }
    public string Description { get; init; } = string.Empty;
    public bool Enabled { get; init; }
    public bool Authorized { get; init; }
    public bool RequiresUsers { get; init; }
    public bool RequiresEmail { get; init; }
    public bool RequiresPhone { get; init; }
    public bool RequiresTemplate { get; init; }
}

public class QueryIntegrationNotificationChannelsCommand : IRequest<List<IntegrationNotificationChannel>>, IModelValidator<QueryIntegrationNotificationChannelsCommand>
{
    [JsonIgnore]
    public Guid IntegrationId { get; set; }
    [JsonIgnore]
    public bool Management { get; set; }
    public static void Validate(AbstractValidator<QueryIntegrationNotificationChannelsCommand> validate) { }
}

public class SetIntegrationNotificationGrantsCommand : IRequest<bool>, IModelValidator<SetIntegrationNotificationGrantsCommand>
{
    [JsonIgnore]
    public Guid IntegrationId { get; set; }
    public List<long> ChannelIds { get; init; } = [];
    public static void Validate(AbstractValidator<SetIntegrationNotificationGrantsCommand> validate)
    {
        validate.RuleFor(x => x.ChannelIds).NotNull().Must(x => x is { Count: <= 100 } && x.All(id => id > 0) && x.Distinct().Count() == x.Count);
    }
}

public class QueryIntegrationNotificationReceiptCommand : IRequest<IntegrationNotificationReceipt>, IModelValidator<QueryIntegrationNotificationReceiptCommand>
{
    [JsonIgnore]
    public Guid IntegrationId { get; set; }
    public Guid Id { get; init; }
    public static void Validate(AbstractValidator<QueryIntegrationNotificationReceiptCommand> validate) => validate.RuleFor(x => x.Id).NotEmpty();
}

namespace MailingSystem.Core.DTOs;

public record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Subject,
    string? ActorName,
    Guid? MailId,
    Guid? WorkflowInstanceId,
    Guid? WorkflowTaskId,
    DateTime CreatedAt,
    DateTime? ReadAt
)
{
    public bool IsRead => ReadAt.HasValue;
    public bool CanOpenTask { get; init; }
    public bool CanOpenMail { get; init; }
}

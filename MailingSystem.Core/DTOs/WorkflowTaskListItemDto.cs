using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowTaskListItemDto(
    Guid Id,
    Guid InstanceId,
    Guid MailId,
    string Subject,
    string WorkflowName,
    string TaskName,
    string InitiatorName,
    string? AssignedUserName,
    string? AssignedUnitName,
    WorkflowTaskStatus Status,
    WorkflowTaskOutcome? Outcome,
    DateTime CreatedAt,
    DateTime? CompletedAt
)
{
    public bool? IsDecisionTask { get; init; }
}

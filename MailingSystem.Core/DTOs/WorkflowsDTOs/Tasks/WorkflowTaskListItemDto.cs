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
    public AssignmentType AssignmentType { get; init; }
    public string? AssignedRoleName { get; init; }
    public bool RequiresDepartmentManager { get; init; }
    public bool IsAssistanceOnly { get; init; }
    public bool IsDelegated { get; init; }
    public string? DelegatedByName { get; init; }
    public string? DelegatedToName { get; init; }
    public bool CanComplete { get; init; }
    public bool CanAssist { get; init; }
}

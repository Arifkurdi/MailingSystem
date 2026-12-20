using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowHistoryDto(
    Guid Id,
    WorkflowEventType EventType,
    string? BpmnElementId,
    Guid? TaskId,
    string? PerformedByName,
    string? Description,
    DateTime CreatedAt,
    string? TaskName,
    WorkflowTaskOutcome? Outcome,
    string? Comment
)
{
    public bool? IsDecisionTask { get; init; }
    public WorkflowDelegationParticipantsDto? Delegation { get; init; }
}

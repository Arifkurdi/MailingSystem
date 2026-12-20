using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowRequesterTrackingDto(
    string Title,
    WorkflowInstanceStatus Status,
    Guid? ActionTaskId,
    string? DecisionReason,
    IReadOnlyList<WorkflowActivityDto> Activity)
{
    public IReadOnlyList<AttachmentDto> Attachments { get; init; } = [];
}

public record WorkflowActivityDto(
    WorkflowEventType Type,
    DateTime CreatedAt,
    string? TaskName = null,
    WorkflowTaskOutcome? Outcome = null,
    bool? IsDecisionTask = null)
{
    public WorkflowDelegationParticipantsDto? Delegation { get; init; }
}

using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowSummaryDto(
    Guid InstanceId,
    string WorkflowName,
    int VersionNumber,
    WorkflowInstanceStatus Status,
    string? CurrentTaskName,
    DateTime StartedAt,
    DateTime? CompletedAt
)
{
    public bool CanTrack { get; init; }
}

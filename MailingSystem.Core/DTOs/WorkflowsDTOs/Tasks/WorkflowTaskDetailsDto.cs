using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowTaskDetailsDto(
    WorkflowTaskListItemDto Task,
    MailDetailsDto Mail,
    Guid Version,
    IReadOnlyList<WorkflowTaskOutcome> AllowedOutcomes,
    string? CompletedByName,
    string? Comment
)
{
    public bool CanComplete { get; init; }
    public bool CanAssist { get; init; }
    public bool CanDelegate { get; init; }
    public bool CanRevokeDelegation { get; init; }
    public WorkflowTaskDelegationDto? ActiveDelegation { get; init; }
    public IReadOnlyList<WorkflowTaskDelegationDto> DelegationHistory { get; init; } = [];
}

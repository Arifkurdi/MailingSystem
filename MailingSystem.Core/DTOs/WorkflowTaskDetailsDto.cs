using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowTaskDetailsDto(
    WorkflowTaskListItemDto Task,
    MailDetailsDto Mail,
    Guid Version,
    IReadOnlyList<WorkflowTaskOutcome> AllowedOutcomes,
    string? CompletedByName,
    string? Comment
);

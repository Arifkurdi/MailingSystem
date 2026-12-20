namespace MailingSystem.Core.DTOs;

public record WorkflowDefinitionDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsActive,
    string CreatedByName,
    DateTime CreatedAt,
    IReadOnlyList<WorkflowVersionSummaryDto> Versions
);

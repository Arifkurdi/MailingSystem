namespace MailingSystem.Core.DTOs;

public record PublishedWorkflowDto(
    Guid DefinitionId,
    Guid VersionId,
    string Name,
    string? Description,
    int VersionNumber
);

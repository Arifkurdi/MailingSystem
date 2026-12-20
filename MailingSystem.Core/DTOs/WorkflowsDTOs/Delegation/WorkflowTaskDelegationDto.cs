namespace MailingSystem.Core.DTOs;

public record WorkflowTaskDelegationDto(
    Guid Id,
    Guid DelegatedById,
    string DelegatedByName,
    Guid DelegatedToId,
    string DelegatedToName,
    string? Reason,
    DateTime CreatedAt,
    DateTime? EndedAt,
    DateTime? RevokedAt
);

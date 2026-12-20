using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowVersionSummaryDto(
    Guid Id,
    int VersionNumber,
    WorkflowVersionStatus Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? PublishedAt
);

using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowRequestDto(
    Guid InstanceId,
    Guid MailId,
    string Subject,
    string WorkflowName,
    int VersionNumber,
    WorkflowInstanceStatus Status,
    string? CurrentTaskName,
    DateTime StartedAt,
    DateTime? CompletedAt
);

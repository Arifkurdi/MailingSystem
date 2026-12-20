using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowExecutionResult(
    Guid InstanceId,
    WorkflowInstanceStatus Status,
    string? CurrentNodeId,
    Guid? PendingTaskId
);

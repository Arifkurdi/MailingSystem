using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowVersionDto(
    Guid Id,
    Guid WorkflowDefinitionId,
    int VersionNumber,
    string BpmnXml,
    WorkflowVersionStatus Status,
    Guid Version
);

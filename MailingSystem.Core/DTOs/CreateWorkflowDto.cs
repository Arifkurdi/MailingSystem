namespace MailingSystem.Core.DTOs;

public record CreateWorkflowDto(string Name, string? Description, string BpmnXml);

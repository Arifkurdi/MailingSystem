namespace MailingSystem.Core.DTOs;

public record SaveWorkflowDraftDto(string BpmnXml, Guid Version);

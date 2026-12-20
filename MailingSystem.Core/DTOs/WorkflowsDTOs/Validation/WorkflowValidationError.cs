namespace MailingSystem.Core.DTOs;

public record WorkflowValidationError(string Message, string? ElementId = null);

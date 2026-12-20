namespace MailingSystem.Core.DTOs;

public record WorkflowValidationResult(IReadOnlyList<WorkflowValidationError> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

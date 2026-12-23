using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;

namespace MailingSystem.Infrastructure.Workflows.Validation;

public class WorkflowValidationException(WorkflowValidationResult result)
    : ValidationException("BPMN validation failed.")
{
    public WorkflowValidationResult Result { get; } = result;
}

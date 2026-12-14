using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;

namespace MailingSystem.Infrastructure.Workflows;

public class WorkflowValidationException(WorkflowValidationResult result)
    : ValidationException("BPMN validation failed.")
{
    public WorkflowValidationResult Result { get; } = result;
}

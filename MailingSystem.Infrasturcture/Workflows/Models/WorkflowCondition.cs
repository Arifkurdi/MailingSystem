using MailingSystem.Core.Enums;

namespace MailingSystem.Infrastructure.Workflows.Models;

public record WorkflowCondition(WorkflowTaskOutcome ExpectedOutcome);

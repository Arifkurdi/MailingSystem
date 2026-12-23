namespace MailingSystem.Infrastructure.Workflows.Models;

public record SequenceFlow(string Id, string SourceId, string TargetId, WorkflowCondition? Condition = null);

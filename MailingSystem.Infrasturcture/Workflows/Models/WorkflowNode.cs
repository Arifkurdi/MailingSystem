using MailingSystem.Core.Enums;

namespace MailingSystem.Infrastructure.Workflows.Models;

public record WorkflowNode(
    string Id,
    string Name,
    WorkflowNodeType Type,
    TaskAssignment? Assignment = null,
    WorkflowTaskOutcome? EndOutcome = null,
    string? DefaultFlowId = null
);

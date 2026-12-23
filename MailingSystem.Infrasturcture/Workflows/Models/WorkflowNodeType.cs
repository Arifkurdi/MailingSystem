namespace MailingSystem.Infrastructure.Workflows.Models;

public enum WorkflowNodeType
{
    StartEvent,
    EndEvent,
    UserTask,
    ExclusiveGateway,
}

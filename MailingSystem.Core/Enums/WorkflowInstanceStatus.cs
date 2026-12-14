namespace MailingSystem.Core.Enums;

public enum WorkflowInstanceStatus
{
    Running = 0,
    Waiting = 1,
    Completed = 2,
    Rejected = 3,
    Cancelled = 4,
    Failed = 5,
}

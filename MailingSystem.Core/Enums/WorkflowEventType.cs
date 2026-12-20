namespace MailingSystem.Core.Enums;

public enum WorkflowEventType
{
    InstanceStarted = 0,
    NodeEntered = 1,
    TaskCreated = 2,
    TaskCompleted = 3,
    TransitionTaken = 4,
    InstanceCompleted = 5,
    InstanceRejected = 6,
    InstanceCancelled = 7,
    InstanceFailed = 8,
    TaskCancelled = 9,
    TaskDelegated = 10,
    TaskDelegationRevoked = 11,
}

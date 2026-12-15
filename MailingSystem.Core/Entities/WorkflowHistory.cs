using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class WorkflowHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkflowInstanceId { get; set; }
    public WorkflowInstance WorkflowInstance { get; set; } = null!;

    public Guid? WorkflowTaskId { get; set; }
    public WorkflowTask? WorkflowTask { get; set; }

    public Guid? PerformedById { get; set; }
    public User? PerformedBy { get; set; }

    public string? BpmnElementId { get; set; }
    public WorkflowEventType EventType { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

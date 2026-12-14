using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class WorkflowInstance
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkflowVersionId { get; set; }
    public WorkflowVersion WorkflowVersion { get; set; } = null!;

    public Guid MailId { get; set; }
    public Mail Mail { get; set; } = null!;

    public Guid StartedById { get; set; }
    public User StartedBy { get; set; } = null!;

    public string? CurrentNodeId { get; set; }
    public WorkflowInstanceStatus Status { get; set; } = WorkflowInstanceStatus.Running;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();

    public ICollection<WorkflowTask> Tasks { get; set; } = new List<WorkflowTask>();
    public ICollection<WorkflowHistory> History { get; set; } = new List<WorkflowHistory>();
}

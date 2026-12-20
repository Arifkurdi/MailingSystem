using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class WorkflowTask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkflowInstanceId { get; set; }
    public WorkflowInstance WorkflowInstance { get; set; } = null!;

    public string BpmnElementId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public Guid? AssignedUserId { get; set; }
    public User? AssignedUser { get; set; }

    public Guid? AssignedUnitId { get; set; }
    public OrganizationalUnit? AssignedUnit { get; set; }

    public Guid? AssignedRoleId { get; set; }
    public Role? AssignedRole { get; set; }

    public Guid? DelegatedToUserId { get; set; }
    public User? DelegatedToUser { get; set; }
    public ICollection<WorkflowTaskDelegation> Delegations { get; set; } = new List<WorkflowTaskDelegation>();

    public Guid? CompletedById { get; set; }
    public User? CompletedBy { get; set; }

    public WorkflowTaskStatus Status { get; set; } = WorkflowTaskStatus.Pending;
    public WorkflowTaskOutcome? Outcome { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

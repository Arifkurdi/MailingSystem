namespace MailingSystem.Core.Entities;

public class WorkflowTaskDelegation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkflowTaskId { get; set; }
    public WorkflowTask WorkflowTask { get; set; } = null!;

    public Guid DelegatedById { get; set; }
    public User DelegatedBy { get; set; } = null!;

    public Guid DelegatedToId { get; set; }
    public User DelegatedTo { get; set; } = null!;

    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

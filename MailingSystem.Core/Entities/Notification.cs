using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public Guid? ActorId { get; set; }

    public User? Actor { get; set; }

    public NotificationType Type { get; set; }

    public string Subject { get; set; } = string.Empty;

    public Guid? MailId { get; set; }

    public Mail? Mail { get; set; }

    public Guid? WorkflowInstanceId { get; set; }

    public WorkflowInstance? WorkflowInstance { get; set; }

    public Guid? WorkflowTaskId { get; set; }

    public WorkflowTask? WorkflowTask { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ReadAt { get; set; }
}
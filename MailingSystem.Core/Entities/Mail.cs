using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class Mail
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public Guid SenderId { get; set; }

    public User Sender { get; set; } = null!;

    public Guid? SelectedWorkflowVersionId { get; set; }

    public WorkflowVersion? SelectedWorkflowVersion { get; set; }

    public MailStatus Status { get; set; } = MailStatus.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? SentAt { get; set; }

    public DateTime? SenderArchivedAt { get; set; }
    public ICollection<MailRecipient> Recipients { get; set; } = new List<MailRecipient>();

    public ICollection<MailAttachment> Attachments { get; set; } = new List<MailAttachment>();

    public Guid Version { get; set; } = Guid.NewGuid();
}

using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class MailRecipient
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MailId { get; set; }

    public Mail Mail { get; set; } = null!;

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public RecipientType Type { get; set; }

    public DateTime? ReadAt { get; set; }

    public DateTime? ArchivedAt { get; set; }
}

namespace MailingSystem.Core.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public Guid OrganizationalUnitId { get; set; }

    public OrganizationalUnit OrganizationalUnit { get; set; } = null!;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    public ICollection<Mail> SentMails { get; set; } = new List<Mail>();

    public ICollection<MailRecipient> ReceivedMails { get; set; } = new List<MailRecipient>();
}

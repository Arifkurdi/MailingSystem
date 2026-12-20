namespace MailingSystem.Core.Entities;

public class MailAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MailId { get; set; }
    public Mail Mail { get; set; } = null!;
    public Guid UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

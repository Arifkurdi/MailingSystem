using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public class MailboxQueryDto
{
    public MailFolder Folder { get; set; } = MailFolder.Inbox;

    public string? Search { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public bool UnreadOnly { get; set; }
}

using MailingSystem.Core.DTOs;

namespace MailingSystem.ViewModel;

public class MailViewModel
{
    public required MailDetailsDto Mail { get; init; }
    public int FolderPage { get; init; } = 1;
    public string FolderName { get; init; } = "Inbox";
    public string? Search { get; init; }
    public bool UnreadOnly { get; init; }
    public bool IsSender { get; init; }
    public bool IsRecipient { get; init; }
}

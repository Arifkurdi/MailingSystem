using MailingSystem.Core.DTOs;

namespace ViewModel;

public class ComposeViewModel
{
    public Guid ReplyToId { get; init; }
    public string ReplyToTitle { get; init; } = string.Empty;
    public string ReplyToAddress { get; init; } = string.Empty;
    public UserDto? ReplyRecipient { get; init; }
    public MailDetailsDto? Draft { get; init; }
    public int DraftFolderPage { get; init; } = 1;
    public string? DraftFolderSearch { get; init; }
}

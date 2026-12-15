using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace ViewModel;

public class HomeViewModel
{
    public MailFolder Folder { get; init; }
    public string FolderName => Folder.ToString();
    public required PagedResult<MailListItemDto> Mails { get; init; }
    public string? Search { get; init; }
    public bool UnreadOnly { get; init; }
}

public record MailRowViewModel(MailListItemDto Mail, HomeViewModel Mailbox);

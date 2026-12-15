namespace MailingSystem.Core.DTOs;

public record MailListItemDto(
    Guid Id,
    string Subject,
    string SenderName,
    string? RecipientNames,
    DateTime CreatedAt,
    DateTime? SentAt,
    bool IsRead,
    bool IsSenderArchived,
    bool IsRecipientArchived
)
{
    public IReadOnlyList<string> RecipientDisplayNames { get; init; } = [];
}

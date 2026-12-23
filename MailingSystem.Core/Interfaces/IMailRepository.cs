using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Interfaces;

public interface IMailRepository
{
    Task<bool> IsActiveUserAsync(Guid userId);
    Task<bool> WorkflowVersionExistsAsync(Guid versionId);
    Task<int> CountActiveUsersAsync(IReadOnlyCollection<Guid> userIds);
    Task<Mail?> GetOwnedDraftAsync(Guid mailId, Guid senderId);
    Task<Mail?> GetMailAsync(Guid mailId, Guid senderId);
    Task<MailRecipient?> GetOwnedRecipientAsync(Guid mailId, Guid userId);
    Task<List<string>> GetAttachmentKeysAsync(Guid mailId);
    Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId);
    Task<PagedResult<MailListItemDto>> GetMailboxAsync(Guid userId, MailboxQueryDto request);
    Task<int> GetUnreadCountAsync(Guid userId);
    void Add(Mail mail);
    void Remove(Mail mail);
    void AddRecipient(MailRecipient recipient);
    Task SaveChangesAsync();
    Task<IDisposable> BeginTransactionAsync();
    Task CommitAsync(IDisposable transaction);
}

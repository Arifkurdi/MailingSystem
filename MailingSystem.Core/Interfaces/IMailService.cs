using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Interfaces;

public interface IMailService
{
    Task<Guid> CreateDraftAsync(Guid senderId, ComposeMailDto dto);

    Task UpdateDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto);

    Task<Guid> SendAsync(Guid senderId, ComposeMailDto dto);

    Task SendDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto);

    Task DeleteDraftAsync(Guid mailId, Guid senderId);

    Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId);
    Task<PagedResult<MailListItemDto>> GetMailboxAsync(Guid userId, MailboxQueryDto query);

    Task SetReadStatusAsync(Guid mailId, Guid userId, bool isRead);

    Task ArchiveAsync(Guid mailId, Guid userId, MailboxSide side);

    Task RestoreAsync(Guid mailId, Guid userId, MailboxSide side);

    Task<int> GetUnreadCountAsync(Guid userId);
}

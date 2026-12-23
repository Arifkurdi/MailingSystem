using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;

namespace MailingSystem.Core.Interfaces;

public interface INotificationRepository
{
    void Add(Notification notification);
    Task<bool> IsActiveUserAsync(Guid userId);
    Task<int> GetUnreadCountAsync(Guid userId);
    Task<PagedResult<NotificationDto>> GetAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize
    );
    Task<Notification?> GetForUserAsync(Guid notificationId, Guid userId);
    Task<int> MarkAllAsReadAsync(Guid userId, DateTime readAt);
    Task SaveChangesAsync();
}

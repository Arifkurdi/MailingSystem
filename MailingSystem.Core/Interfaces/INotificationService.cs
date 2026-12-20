using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;

namespace MailingSystem.Core.Interfaces;

public interface INotificationService
{
    void AddNotifications(
        IEnumerable<Notification> notifications);

    void QueueRefresh(IEnumerable<Guid> userIds);

    Task PublishCommittedAsync();
    void ClearPending();

    Task<PagedResult<NotificationDto>> GetAsync(
        Guid userId,
        bool unreadOnly = false,
        int page = 1,
        int pageSize = 20);

    Task<int> GetUnreadCountAsync(Guid userId);

    Task MarkAsReadAsync(
        Guid notificationId,
        Guid userId);

    Task MarkAllAsReadAsync(Guid userId);
}

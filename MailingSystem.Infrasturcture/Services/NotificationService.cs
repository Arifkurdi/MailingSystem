using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MailingSystem.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly INotificationPublisher? _publisher;
    private readonly ILogger<NotificationService> _logger;
    private readonly HashSet<Guid> _pendingRecipients = [];

    private readonly INotificationRepository _notificationRepository;

    public NotificationService(
        INotificationRepository notificationRepository,
        INotificationPublisher? publisher = null,
        ILogger<NotificationService>? logger = null
    )
    {
        _notificationRepository = notificationRepository;
        _publisher = publisher;
        _logger = logger ?? NullLogger<NotificationService>.Instance;
    }

    public void AddNotifications(IEnumerable<Notification> notifications)
    {
        foreach (var notification in notifications)
        {
            _notificationRepository.Add(notification);
            _pendingRecipients.Add(notification.UserId);
        }
    }

    public Task PublishCommittedAsync() =>
        _pendingRecipients.Count == 0
            ? Task.CompletedTask
            : PublishRefreshAsync(_pendingRecipients);

    private async Task PublishRefreshAsync(IEnumerable<Guid> userIds)
    {
        if (_publisher is null)
            return;

        try
        {
            await _publisher.NotifyChangedAsync(userIds);
        }
        catch (Exception error)
        {
            // Committed records remain available when real-time delivery fails.
            _logger.LogWarning(error, "Could not publish a notification refresh.");
        }
    }

    public void QueueRefresh(IEnumerable<Guid> userIds) => _pendingRecipients.UnionWith(userIds);

    public void ClearPending() => _pendingRecipients.Clear();

    public async Task<int> GetUnreadCountAsync(Guid userId)
    {
        await EnsureActiveUserAsync(userId);

        return await _notificationRepository.GetUnreadCountAsync(userId);
    }

    public async Task<PagedResult<NotificationDto>> GetAsync(
        Guid userId,
        bool unreadOnly = false,
        int page = 1,
        int pageSize = 20
    )
    {
        await EnsureActiveUserAsync(userId);

        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            throw new ValidationException("Invalid pagination parameters.");
        }

        return await _notificationRepository.GetAsync(userId, unreadOnly, page, pageSize);
    }

    public async Task MarkAsReadAsync(Guid notificationId, Guid userId)
    {
        await EnsureActiveUserAsync(userId);

        var notification = await _notificationRepository.GetForUserAsync(notificationId, userId);

        if (notification is null)
        {
            throw new KeyNotFoundException("Notification not found.");
        }

        if (notification.ReadAt.HasValue)
            return;

        notification.ReadAt = DateTime.UtcNow;

        await _notificationRepository.SaveChangesAsync();
        await PublishRefreshAsync([userId]);
    }

    public async Task MarkAllAsReadAsync(Guid userId)
    {
        await EnsureActiveUserAsync(userId);

        var now = DateTime.UtcNow;

        var changed = await _notificationRepository.MarkAllAsReadAsync(userId, now);
        if (changed > 0)
            await PublishRefreshAsync([userId]);
    }

    private async Task EnsureActiveUserAsync(Guid userId)
    {
        var exists = await _notificationRepository.IsActiveUserAsync(userId);

        if (!exists)
        {
            throw new UnauthorizedAccessException("Invalid or inactive employee.");
        }
    }
}

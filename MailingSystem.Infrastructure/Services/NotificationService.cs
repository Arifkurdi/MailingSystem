using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MailingSystem.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _context;
    private readonly INotificationPublisher? _publisher;
    private readonly WorkflowTaskAccess _taskAccess;
    private readonly ILogger<NotificationService> _logger;
    private readonly HashSet<Guid> _pendingRecipients = [];

    public NotificationService(AppDbContext context, INotificationPublisher? publisher = null,
        WorkflowTaskAccess? taskAccess = null, ILogger<NotificationService>? logger = null)
    {
        _context = context;
        _publisher = publisher;
        _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);
        _logger = logger ?? NullLogger<NotificationService>.Instance;
    }

    public void AddNotifications(
        IEnumerable<Notification> notifications)
    {
        foreach (var notification in notifications)
        {
            _context.Notifications.Add(notification);
            _pendingRecipients.Add(notification.UserId);
        }
    }

    public Task PublishCommittedAsync() => _pendingRecipients.Count == 0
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

        return await _context.Notifications
            .CountAsync(n =>
                n.UserId == userId &&
                n.ReadAt == null);
    }
    public async Task<PagedResult<NotificationDto>> GetAsync(
        Guid userId,
        bool unreadOnly = false,
        int page = 1,
        int pageSize = 20)
    {
        await EnsureActiveUserAsync(userId);

        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            throw new ValidationException(
                "Invalid pagination parameters.");
        }

        var query = _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (unreadOnly)
        {
            query = query.Where(n => n.ReadAt == null);
        }

        var totalCount = await query.CountAsync();

        var totalPages = Math.Max(
            1,
            (int)Math.Ceiling(
                (double)totalCount / pageSize));

        page = Math.Min(page, totalPages);

        var visibleTasks = _taskAccess.GetVisibleTasks(userId);
        var visibleMail = MailService.VisibleCorrespondence(_context, _taskAccess, userId);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(
                n.Id,
                n.Type,
                n.Subject,
                n.Actor == null
                    ? null
                    : n.Actor.FullName,
                n.MailId,
                n.WorkflowInstanceId,
                n.WorkflowTaskId,
                n.CreatedAt,
                n.ReadAt
            )
            {
                CanOpenTask = (n.Type == NotificationType.WorkflowTaskDelegated ||
                    n.Type == NotificationType.WorkflowTaskDelegationRevoked ||
                    n.Type == NotificationType.DelegatedTaskCompleted) &&
                    visibleTasks.Any(task => task.Id == n.WorkflowTaskId),
                CanOpenMail = n.Type == NotificationType.DelegatedTaskCompleted &&
                    visibleMail.Any(mail => mail.Id == n.MailId),
            })
            .ToListAsync();

        return new PagedResult<NotificationDto>(
            items,
            totalCount,
            page,
            pageSize);
    }
    public async Task MarkAsReadAsync(
    Guid notificationId,
    Guid userId)
    {
        await EnsureActiveUserAsync(userId);

        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n =>
                n.Id == notificationId &&
                n.UserId == userId);

        if (notification is null)
        {
            throw new KeyNotFoundException(
                "Notification not found.");
        }

        if (notification.ReadAt.HasValue)
            return;

        notification.ReadAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await PublishRefreshAsync([userId]);
    }

    public async Task MarkAllAsReadAsync(Guid userId)
    {
        await EnsureActiveUserAsync(userId);

        var now = DateTime.UtcNow;

        var changed = await _context.Notifications
            .Where(n =>
                n.UserId == userId &&
                n.ReadAt == null)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    n => n.ReadAt,
                    (DateTime?)now));
        if (changed > 0)
            await PublishRefreshAsync([userId]);
    }

    private async Task EnsureActiveUserAsync(Guid userId)
    {
        var exists = await _context.Users
            .AnyAsync(u =>
                u.Id == userId &&
                u.IsActive);

        if (!exists)
        {
            throw new UnauthorizedAccessException(
                "Invalid or inactive employee.");
        }
    }

}

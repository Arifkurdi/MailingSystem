using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence.Repositories;

public class NotificationRepository(AppDbContext context, WorkflowTaskAccess taskAccess)
    : INotificationRepository
{
    public void Add(Notification notification) => context.Notifications.Add(notification);

    public Task<bool> IsActiveUserAsync(Guid userId) =>
        context.Users.AnyAsync(u => u.Id == userId && u.IsActive);

    public Task<int> GetUnreadCountAsync(Guid userId) =>
        context.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null);

    public Task<Notification?> GetForUserAsync(Guid notificationId, Guid userId) =>
        context.Notifications.FirstOrDefaultAsync(n =>
            n.Id == notificationId && n.UserId == userId
        );

    public Task<int> MarkAllAsReadAsync(Guid userId, DateTime readAt) =>
        context
            .Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAt, (DateTime?)readAt));

    public Task SaveChangesAsync() => context.SaveChangesAsync();

    public async Task<PagedResult<NotificationDto>> GetAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize
    )
    {
        var query = context.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (unreadOnly)
            query = query.Where(n => n.ReadAt == null);
        var count = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)count / pageSize));
        page = Math.Min(page, totalPages);
        var visibleTasks = taskAccess.GetVisibleTasks(userId);
        var visibleMail = MailRepository.VisibleCorrespondence(context, taskAccess, userId);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(
                n.Id,
                n.Type,
                n.Subject,
                n.Actor == null ? null : n.Actor.FullName,
                n.MailId,
                n.WorkflowInstanceId,
                n.WorkflowTaskId,
                n.CreatedAt,
                n.ReadAt
            )
            {
                CanOpenTask =
                    (
                        n.Type == NotificationType.WorkflowTaskDelegated
                        || n.Type == NotificationType.WorkflowTaskDelegationRevoked
                        || n.Type == NotificationType.DelegatedTaskCompleted
                    ) && visibleTasks.Any(task => task.Id == n.WorkflowTaskId),
                CanOpenMail =
                    n.Type == NotificationType.DelegatedTaskCompleted
                    && visibleMail.Any(mail => mail.Id == n.MailId),
            })
            .ToListAsync();
        return new PagedResult<NotificationDto>(items, count, page, pageSize);
    }
}

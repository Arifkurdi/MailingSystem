using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public sealed record SidebarState(bool ShowWorkflows, int UnreadCount, int PendingCount);

public sealed class SidebarQuery(AppDbContext context, WorkflowTaskAccess? taskAccess = null)
{
    private readonly WorkflowTaskAccess _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);

    public async Task<SidebarState> GetAsync(Guid? userId, bool workflowsEnabled)
    {
        if (userId is not Guid employeeId)
            return new(false, 0, 0);

        var unread = context.MailRecipients.Where(r =>
            r.UserId == employeeId
            && r.Mail.Status == MailingSystem.Core.Enums.MailStatus.Sent
            && r.ReadAt == null
            && r.ArchivedAt == null
        );
        var profile = await context
            .Users.AsNoTracking()
            .Where(user => user.Id == employeeId && user.IsActive)
            .Select(user => (int?)unread.Count())
            .SingleOrDefaultAsync();
        if (profile is null)
            return new(false, 0, 0);

        var pendingCount = workflowsEnabled
            ? await _taskAccess.GetActionableTasks(employeeId).CountAsync()
            : 0;
        return new(workflowsEnabled, profile.Value, pendingCount);
    }
}

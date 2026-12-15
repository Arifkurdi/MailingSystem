using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public sealed record SidebarState(bool ShowWorkflows, int UnreadCount, int PendingCount);

public sealed class SidebarQuery(AppDbContext context)
{
    public async Task<SidebarState> GetAsync(Guid? userId, bool workflowsEnabled)
    {
        if (userId is not Guid employeeId)
            return new(false, 0, 0);

        var unread = MailService.UnreadInboxRecipients(context, employeeId);
        var profile = await context.Users.AsNoTracking()
            .Where(user => user.Id == employeeId && user.IsActive)
            .Select(user => new { user.OrganizationalUnitId, UnreadCount = unread.Count() })
            .SingleOrDefaultAsync();
        if (profile is null)
            return new(false, 0, 0);

        var pendingCount = workflowsEnabled
            ? await WorkflowTaskEligibility.PendingFor(context.WorkflowTasks.AsNoTracking(), employeeId,
                profile.OrganizationalUnitId).CountAsync()
            : 0;
        return new(workflowsEnabled, profile.UnreadCount, pendingCount);
    }
}

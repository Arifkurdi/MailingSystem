using System.Linq.Expressions;
using MailingSystem.Core.Constants;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace MailingSystem.Infrastructure.Workflows;

public class WorkflowTaskAccess(AppDbContext context)
{
    private static readonly Expression<Func<User, Guid?, Guid?, Guid?, bool>> Eligibility = (
        employee,
        userId,
        unitId,
        roleId
    ) =>
        employee.IsActive
        && (
            (roleId == null && unitId == null && userId == employee.Id)
            || (
                roleId == null
                && userId == null
                && unitId == employee.OrganizationalUnitId
                && employee.UserRoles.Any(membership =>
                    membership.Role.IsActive && membership.Role.Code == RoleCodes.Manager
                )
            )
            || (
                roleId != null
                && unitId == employee.OrganizationalUnitId
                && (userId == null || userId == employee.Id)
                && employee.UserRoles.Any(membership =>
                    membership.RoleId == roleId && membership.Role.IsActive
                )
            )
        );

    public IQueryable<User> EligibleUsers(TaskAssignment assignment)
    {
        var supported = assignment switch
        {
            { Type: AssignmentType.User, UserId: not null, DepartmentId: null, RoleId: null } =>
                true,
            {
                Type: AssignmentType.Department,
                UserId: null,
                DepartmentId: not null,
                RoleId: null
            } => true,
            { Type: AssignmentType.Role, DepartmentId: not null, RoleId: not null } => true,
            _ => false,
        };
        if (!supported)
            throw new InvalidOperationException("Unsupported task assignment.");

        Expression<Func<Guid?>> user = () => assignment.UserId;
        Expression<Func<Guid?>> unit = () => assignment.DepartmentId;
        Expression<Func<Guid?>> role = () => assignment.RoleId;
        var employee = Eligibility.Parameters[0];
        var body = BindEligibility(employee, user.Body, unit.Body, role.Body);
        return context
            .Users.AsNoTracking()
            .Where(Expression.Lambda<Func<User, bool>>(body, employee));
    }

    public IQueryable<WorkflowTask> GetOriginalActionableTasks(Guid userId) =>
        CurrentPending(OriginalAssignments(userId));

    public IQueryable<WorkflowTask> GetActionableTasks(Guid userId) =>
        CurrentPending(EffectiveAssignments(userId));

    internal IQueryable<WorkflowTask> GetDelegatableTasks(Guid userId) =>
        GetOriginalActionableTasks(userId)
            .Where(task =>
                task.DelegatedToUserId == null
                && !task.Delegations.Any(record => record.EndedAt == null)
            );

    internal IQueryable<User> EligibleDelegates(Guid userId) =>
        context
            .Users.AsNoTracking()
            .Where(candidate =>
                candidate.IsActive
                && candidate.Id != userId
                && context.Users.Any(actor =>
                    actor.Id == userId
                    && actor.IsActive
                    && actor.OrganizationalUnitId == candidate.OrganizationalUnitId
                )
            );

    internal IQueryable<User> GetOriginalEligibleUsers(WorkflowTask task)
    {
        var type =
            task.AssignedRoleId is not null ? AssignmentType.Role
            : task.AssignedUnitId is not null ? AssignmentType.Department
            : AssignmentType.User;
        return EligibleUsers(
            new(type, task.AssignedUserId, task.AssignedUnitId, task.AssignedRoleId)
        );
    }

    public Task<bool> CanCompleteAsync(Guid taskId, Guid userId) =>
        GetActionableTasks(userId).AnyAsync(task => task.Id == taskId);

    // A former delegate who completed the task can still get a stale-token response on retry.
    internal async Task<bool> IsAssignedAsync(Guid taskId, Guid userId) =>
        await EffectiveAssignments(userId).AnyAsync(task => task.Id == taskId)
        || await GetCompletedTasks(userId).AnyAsync(task => task.Id == taskId);

    public IQueryable<WorkflowTask> GetAssistanceTasks(Guid userId) =>
        CurrentPending(context.WorkflowTasks.AsNoTracking())
            .Where(task =>
                task.AssignedUserId == null
                && task.AssignedRoleId == null
                && task.AssignedUnitId != null
                && context.Users.Any(employee =>
                    employee.Id == userId
                    && employee.IsActive
                    && employee.OrganizationalUnitId == task.AssignedUnitId
                    && employee.UserRoles.Any(membership =>
                        membership.Role.IsActive && membership.Role.Code == RoleCodes.Secretary
                    )
                )
            );

    public IQueryable<WorkflowTask> GetVisiblePendingTasks(Guid userId)
    {
        var actionable = GetActionableTasks(userId);
        var original = GetOriginalActionableTasks(userId);
        var assistance = GetAssistanceTasks(userId);
        return context
            .WorkflowTasks.AsNoTracking()
            .Where(task =>
                actionable.Any(eligible => eligible.Id == task.Id)
                || original.Any(eligible => eligible.Id == task.Id)
                || assistance.Any(eligible => eligible.Id == task.Id)
            );
    }

    internal IQueryable<WorkflowTask> GetCompletedTasks(Guid userId) =>
        context
            .WorkflowTasks.AsNoTracking()
            .Where(task =>
                task.Status == WorkflowTaskStatus.Completed && task.CompletedById == userId
            );

    internal IQueryable<WorkflowTask> GetVisibleTasks(Guid userId)
    {
        var pending = GetVisiblePendingTasks(userId);
        var completed = GetCompletedTasks(userId);
        return context
            .WorkflowTasks.AsNoTracking()
            .Where(task =>
                pending.Any(visible => visible.Id == task.Id)
                || completed.Any(visible => visible.Id == task.Id)
            );
    }

    internal IQueryable<WorkflowTask> GetCurrentPendingTasks() =>
        CurrentPending(context.WorkflowTasks.AsNoTracking());

    internal static bool IsAtCurrentNode(WorkflowTask task) =>
        task.WorkflowInstance.Status == WorkflowInstanceStatus.Waiting
        && task.BpmnElementId == task.WorkflowInstance.CurrentNodeId;

    private static IQueryable<WorkflowTask> CurrentPending(IQueryable<WorkflowTask> tasks) =>
        tasks.Where(task =>
            task.Status == WorkflowTaskStatus.Pending
            && task.WorkflowInstance.Status == WorkflowInstanceStatus.Waiting
            && task.BpmnElementId == task.WorkflowInstance.CurrentNodeId
        );

    private IQueryable<WorkflowTask> EffectiveAssignments(Guid userId)
    {
        var original = OriginalAssignments(userId);
        return context
            .WorkflowTasks.AsNoTracking()
            .Where(task =>
                (
                    task.DelegatedToUserId == null
                    && !task.Delegations.Any(record => record.EndedAt == null)
                    && original.Any(eligible => eligible.Id == task.Id)
                )
                || (
                    task.DelegatedToUserId == userId
                    && task.Delegations.Any(record =>
                        record.EndedAt == null
                        && record.DelegatedToId == userId
                        && record.DelegatedBy.IsActive
                        && record.DelegatedTo.IsActive
                        && record.DelegatedBy.OrganizationalUnitId
                            == record.DelegatedTo.OrganizationalUnitId
                    )
                )
            );
    }

    private IQueryable<WorkflowTask> OriginalAssignments(Guid userId)
    {
        var employees = context.Users.Where(employee => employee.Id == userId);
        var task = Expression.Parameter(typeof(WorkflowTask), "task");
        var employee = Eligibility.Parameters[0];
        // Bind the same predicate to persisted task columns, keeping the lookup correlated in SQL.
        var body = BindEligibility(
            employee,
            Expression.Property(task, nameof(WorkflowTask.AssignedUserId)),
            Expression.Property(task, nameof(WorkflowTask.AssignedUnitId)),
            Expression.Property(task, nameof(WorkflowTask.AssignedRoleId))
        );
        var hasEligibleEmployee = Expression.Call(
            typeof(Queryable),
            nameof(Queryable.Any),
            [typeof(User)],
            employees.Expression,
            Expression.Lambda<Func<User, bool>>(body, employee)
        );

        return context
            .WorkflowTasks.AsNoTracking()
            .Where(Expression.Lambda<Func<WorkflowTask, bool>>(hasEligibleEmployee, task));
    }

    private static Expression BindEligibility(params Expression[] arguments) =>
        new ReplacingExpressionVisitor(Eligibility.Parameters, arguments).Visit(Eligibility.Body)!;
}

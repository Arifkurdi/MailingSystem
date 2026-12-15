using System.Linq.Expressions;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using Microsoft.EntityFrameworkCore.Query;

namespace MailingSystem.Infrastructure.Workflows;

internal static class WorkflowTaskEligibility
{
    private static readonly Expression<Func<WorkflowTask, Guid, Guid, bool>> Assignment =
        (task, employeeId, directUnitId) => task.AssignedUserId == employeeId || task.AssignedUnitId == directUnitId;

    private static readonly Func<WorkflowTask, Guid, Guid, bool> MatchesAssignment = Assignment.Compile();

    private static readonly Expression<Func<WorkflowTask, bool>> CurrentNode =
        task => task.WorkflowInstance.Status == WorkflowInstanceStatus.Waiting &&
                task.BpmnElementId == task.WorkflowInstance.CurrentNodeId;

    private static readonly Func<WorkflowTask, bool> MatchesCurrentNode = CurrentNode.Compile();

    public static bool IsAssignedTo(WorkflowTask task, User employee) =>
        MatchesAssignment(task, employee.Id, employee.OrganizationalUnitId);

    public static bool IsAtCurrentNode(WorkflowTask task) => MatchesCurrentNode(task);

    public static IQueryable<WorkflowTask> CurrentPending(IQueryable<WorkflowTask> tasks) =>
        tasks.Where(task => task.Status == WorkflowTaskStatus.Pending).Where(CurrentNode);

    public static IQueryable<WorkflowTask> PendingFor(IQueryable<WorkflowTask> tasks, Guid employeeId, Guid directUnitId)
    {
        // Bind captured values so EF translates the shared predicate with SQL parameters.
        Expression<Func<Guid>> employee = () => employeeId;
        Expression<Func<Guid>> unit = () => directUnitId;
        var body = new ReplacingExpressionVisitor(
            [Assignment.Parameters[1], Assignment.Parameters[2]], [employee.Body, unit.Body]).Visit(Assignment.Body)!;
        return CurrentPending(tasks).Where(Expression.Lambda<Func<WorkflowTask, bool>>(body, Assignment.Parameters[0]));
    }

    public static IQueryable<WorkflowTask> CompletedBy(IQueryable<WorkflowTask> tasks, Guid employeeId) =>
        tasks.Where(task => task.Status == WorkflowTaskStatus.Completed && task.CompletedById == employeeId);
}

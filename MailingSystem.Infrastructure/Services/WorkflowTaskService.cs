using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class WorkflowTaskService(AppDbContext context, BpmnParser parser, IMailService mailService)
    : IWorkflowTaskService
{
    private static readonly Expression<Func<WorkflowTask, WorkflowTaskListItemDto>> TaskProjection =
        task => new WorkflowTaskListItemDto(
            task.Id, task.WorkflowInstanceId, task.WorkflowInstance.MailId, task.WorkflowInstance.Mail.Subject,
            task.WorkflowInstance.WorkflowVersion.WorkflowDefinition.Name, task.Name,
            task.WorkflowInstance.StartedBy.FullName,
            task.AssignedUser == null ? null : task.AssignedUser.FullName,
            task.AssignedUnit == null ? null : task.AssignedUnit.Name,
            task.Status, task.Outcome, task.CreatedAt, task.CompletedAt
        );

    private static readonly Func<WorkflowTask, WorkflowTaskListItemDto> ProjectTask = TaskProjection.Compile();

    public async Task<PagedResult<WorkflowTaskListItemDto>> GetPendingTasksAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        var unitId = await RequireActiveEmployeeUnitAsync(userId);
        return await PaginateAsync(PendingTasks(userId, unitId)
            .OrderByDescending(task => task.CreatedAt).ThenByDescending(task => task.Id)
            .Select(TaskProjection), page, pageSize);
    }

    public async Task<PagedResult<WorkflowTaskListItemDto>> GetCompletedTasksAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        await RequireActiveEmployeeUnitAsync(userId);
        var result = await PaginateAsync(CompletedTasks(userId)
            .OrderByDescending(task => task.CompletedAt).ThenByDescending(task => task.Id)
            .Select(TaskProjection), page, pageSize);

        // Only approved rows need the pinned graph to distinguish an approval from a completion.
        var approvedIds = result.Items.Where(task => task.Outcome == WorkflowTaskOutcome.Approved)
            .Select(task => task.Id).ToArray();
        if (approvedIds.Length == 0)
            return result;

        var taskNodes = await CompletedTasks(userId).Where(task => approvedIds.Contains(task.Id))
            .Select(task => new { task.Id, task.BpmnElementId, task.WorkflowInstance.WorkflowVersionId })
            .ToDictionaryAsync(task => task.Id);
        var pinnedVersionIds = taskNodes.Values.Select(task => task.WorkflowVersionId).Distinct().ToArray();
        var versions = await context.WorkflowVersions.AsNoTracking().Where(version => pinnedVersionIds.Contains(version.Id))
            .Select(version => new { version.Id, version.BpmnXml }).ToListAsync();
        var graphs = versions.ToDictionary(version => version.Id, version => ParseGraph(version.BpmnXml));

        return result with
        {
            Items = result.Items.Select(task =>
                taskNodes.TryGetValue(task.Id, out var node) && graphs.TryGetValue(node.WorkflowVersionId, out var graph)
                    ? task with { IsDecisionTask = graph?.IsDecisionTask(node.BpmnElementId) }
                    : task
            ).ToArray(),
        };
    }

    public async Task<WorkflowTaskDetailsDto?> GetTaskAsync(Guid taskId, Guid userId)
    {
        var unitId = await RequireActiveEmployeeUnitAsync(userId);
        var pending = PendingTasks(userId, unitId);
        var completed = CompletedTasks(userId);
        var task = await context.WorkflowTasks.AsNoTracking()
            .Where(task => task.Id == taskId &&
                (pending.Any(eligible => eligible.Id == task.Id) || completed.Any(prior => prior.Id == task.Id)))
            .Include(task => task.WorkflowInstance).ThenInclude(instance => instance.Mail)
            .Include(task => task.WorkflowInstance).ThenInclude(instance => instance.StartedBy)
            .Include(task => task.WorkflowInstance).ThenInclude(instance => instance.WorkflowVersion)
                .ThenInclude(version => version.WorkflowDefinition)
            .Include(task => task.AssignedUser)
            .Include(task => task.AssignedUnit)
            .Include(task => task.CompletedBy)
            .SingleOrDefaultAsync();
        if (task is null)
            return null;

        var mail = await mailService.GetByIdAsync(task.WorkflowInstance.MailId, userId);
        if (mail is null)
            return null;

        var graph = ParseGraph(task.WorkflowInstance.WorkflowVersion.BpmnXml);
        var isDecisionTask = graph?.IsDecisionTask(task.BpmnElementId);
        IReadOnlyList<WorkflowTaskOutcome> outcomes = (task.Status, isDecisionTask) switch
        {
            (WorkflowTaskStatus.Pending, true) => [WorkflowTaskOutcome.Approved, WorkflowTaskOutcome.Rejected],
            (WorkflowTaskStatus.Pending, false) when graph!.Nodes.Any(node => node.Id == task.BpmnElementId &&
                node.Type == WorkflowNodeType.UserTask) => [WorkflowTaskOutcome.Approved],
            _ => [],
        };

        return new WorkflowTaskDetailsDto(
            ProjectTask(task) with { IsDecisionTask = isDecisionTask }, mail, task.Version, outcomes,
            task.CompletedBy?.FullName, task.Comment
        );
    }

    public async Task<PagedResult<WorkflowRequestDto>> GetMyRequestsAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        await RequireActiveEmployeeUnitAsync(userId);
        var query = context.WorkflowInstances.AsNoTracking()
            .Where(instance => instance.StartedById == userId)
            .OrderByDescending(instance => instance.StartedAt).ThenByDescending(instance => instance.Id)
            .Select(instance => new WorkflowRequestDto(
                instance.Id, instance.MailId, instance.Mail.Subject, instance.WorkflowVersion.WorkflowDefinition.Name,
                instance.WorkflowVersion.VersionNumber, instance.Status,
                instance.Tasks.Where(task => task.Status == WorkflowTaskStatus.Pending &&
                    task.BpmnElementId == instance.CurrentNodeId).Select(task => task.Name).FirstOrDefault(),
                instance.StartedAt, instance.CompletedAt));
        return await PaginateAsync(query, page, pageSize);
    }

    public Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId) =>
        GetTrackingAsync(instanceId, userId, requesterOnly: true);

    public async Task<WorkflowRequesterTrackingDto?> GetRequesterTrackingAsync(Guid instanceId, Guid userId)
    {
        var snapshot = await ReadTrackingAsync(instanceId, userId, requesterOnly: true);
        return snapshot is null ? null : WorkflowTrackingProjection.BuildRequester(
            BuildTracking(snapshot), snapshot.Subject, snapshot.StartedAt, snapshot.PendingTaskId, snapshot.ActionTaskId);
    }

    // Staff allowlist authorization is enforced at the MVC entry points.
    public Task<WorkflowTrackingDto?> GetAuditAsync(Guid instanceId, Guid staffId) =>
        GetTrackingAsync(instanceId, staffId, requesterOnly: false);

    private async Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId, bool requesterOnly)
    {
        var snapshot = await ReadTrackingAsync(instanceId, userId, requesterOnly);
        return snapshot is null ? null : BuildTracking(snapshot);
    }

    private WorkflowTrackingDto BuildTracking(TrackingSnapshot snapshot) =>
        WorkflowTrackingProjection.BuildTracking(snapshot.Instance, snapshot.History, ParseGraph(snapshot.Instance.BpmnXml));

    public async Task<PagedResult<WorkflowRequestDto>> GetAuditRequestsAsync(Guid definitionId, Guid staffId, int page)
    {
        await RequireActiveEmployeeUnitAsync(staffId);
        var query = context.WorkflowInstances.AsNoTracking()
            .Where(instance => instance.WorkflowVersion.WorkflowDefinitionId == definitionId)
            .OrderByDescending(instance => instance.StartedAt).ThenByDescending(instance => instance.Id)
            .Select(instance => new WorkflowRequestDto(
                instance.Id, instance.MailId, instance.Mail.Subject, instance.WorkflowVersion.WorkflowDefinition.Name,
                instance.WorkflowVersion.VersionNumber, instance.Status, null, instance.StartedAt, instance.CompletedAt));
        return await PaginateAsync(query, page, 20);
    }

    private async Task<TrackingSnapshot?> ReadTrackingAsync(Guid instanceId, Guid userId, bool requesterOnly)
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            // A deferred SQLite transaction keeps the instance and history on one read snapshot.
            var connection = (SqliteConnection)context.Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: true);
            await using var enlisted = await context.Database.UseTransactionAsync(transaction);
            var unitId = await RequireActiveEmployeeUnitAsync(userId);
            var instance = await context.WorkflowInstances.AsNoTracking()
                .Where(instance => instance.Id == instanceId && (!requesterOnly || instance.StartedById == userId))
                .Select(instance => new
                {
                    Metadata = new WorkflowTrackingMetadata(instance.Id, instance.WorkflowVersion.WorkflowDefinitionId,
                        instance.WorkflowVersion.WorkflowDefinition.Name, instance.WorkflowVersion.VersionNumber,
                        instance.WorkflowVersion.BpmnXml, instance.Status, instance.CurrentNodeId),
                    instance.Mail.Subject, instance.StartedAt,
                }).SingleOrDefaultAsync();
            if (instance is null)
                return null;

            Guid? pendingTaskId = null;
            Guid? actionTaskId = null;
            if (requesterOnly && instance.Metadata.Status == WorkflowInstanceStatus.Waiting)
            {
                var pendingForActor = PendingTasks(userId, unitId);
                var pending = await WorkflowTaskEligibility.CurrentPending(context.WorkflowTasks.AsNoTracking())
                    .Where(task => task.WorkflowInstanceId == instanceId)
                    .Select(task => new { task.Id, CanAct = pendingForActor.Any(eligible => eligible.Id == task.Id) })
                    .SingleOrDefaultAsync();
                pendingTaskId = pending?.Id;
                actionTaskId = pending is { CanAct: true } ? pending.Id : null;
            }

            var history = await context.WorkflowHistory.AsNoTracking()
                .Where(entry => entry.WorkflowInstanceId == instanceId)
                .OrderBy(entry => entry.CreatedAt).ThenBy(entry => entry.Id)
                .Select(entry => new WorkflowHistoryDto(
                    entry.Id, entry.EventType, entry.BpmnElementId, entry.WorkflowTaskId,
                    entry.PerformedBy == null ? null : entry.PerformedBy.FullName, entry.Description, entry.CreatedAt,
                    entry.WorkflowTask == null ? null : entry.WorkflowTask.Name,
                    entry.EventType == WorkflowEventType.TaskCompleted && entry.WorkflowTask != null
                        ? entry.WorkflowTask.Outcome : null,
                    entry.EventType == WorkflowEventType.TaskCompleted && entry.WorkflowTask != null
                        ? entry.WorkflowTask.Comment : null
                )).ToListAsync();
            await transaction.CommitAsync();

            return new TrackingSnapshot(instance.Metadata, history, instance.Subject, instance.StartedAt,
                pendingTaskId, actionTaskId);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private sealed record TrackingSnapshot(
        WorkflowTrackingMetadata Instance, IReadOnlyList<WorkflowHistoryDto> History, string Subject,
        DateTime StartedAt, Guid? PendingTaskId, Guid? ActionTaskId);

    public async Task<int> GetPendingCountAsync(Guid userId) =>
        await PendingTasks(userId, await RequireActiveEmployeeUnitAsync(userId)).CountAsync();

    private IQueryable<WorkflowTask> PendingTasks(Guid userId, Guid unitId) =>
        WorkflowTaskEligibility.PendingFor(context.WorkflowTasks.AsNoTracking(), userId, unitId);

    private IQueryable<WorkflowTask> CompletedTasks(Guid userId) =>
        WorkflowTaskEligibility.CompletedBy(context.WorkflowTasks.AsNoTracking(), userId);

    private async Task<Guid> RequireActiveEmployeeUnitAsync(Guid userId) =>
        await context.Users.AsNoTracking().Where(user => user.Id == userId && user.IsActive)
            .Select(user => (Guid?)user.OrganizationalUnitId).SingleOrDefaultAsync()
        ?? throw new UnauthorizedAccessException("Invalid or inactive employee.");

    private WorkflowGraph? ParseGraph(string xml)
    {
        parser.Validate(xml, out var graph);
        return graph;
    }

    private static async Task<PagedResult<T>> PaginateAsync<T>(IQueryable<T> query, int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ValidationException("Invalid pagination parameters.");

        var count = await query.CountAsync();
        if (count == 0)
            return new PagedResult<T>([], 0, 1, pageSize);

        page = Math.Min(page, (int)Math.Ceiling((double)count / pageSize));
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T>(items, count, page, pageSize);
    }
}

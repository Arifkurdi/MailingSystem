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
        var unitId = await GetActiveUnitAsync(userId);
        return await PaginateAsync(PendingTasks(userId, unitId)
            .OrderByDescending(task => task.CreatedAt).ThenByDescending(task => task.Id)
            .Select(TaskProjection), page, pageSize);
    }

    public async Task<PagedResult<WorkflowTaskListItemDto>> GetCompletedTasksAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        await GetActiveUnitAsync(userId);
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
        var versionIds = taskNodes.Values.Select(task => task.WorkflowVersionId).Distinct().ToArray();
        var versions = await context.WorkflowVersions.AsNoTracking().Where(version => versionIds.Contains(version.Id))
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
        var unitId = await GetActiveUnitAsync(userId);
        var accessibleIds = PendingTasks(userId, unitId).Select(task => task.Id)
            .Concat(CompletedTasks(userId).Select(task => task.Id));
        var task = await context.WorkflowTasks.AsNoTracking()
            .Where(task => task.Id == taskId && accessibleIds.Contains(task.Id))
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
        await GetActiveUnitAsync(userId);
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

    public async Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId) =>
        (await ReadTrackingAsync(instanceId, userId, requesterOnly: true))?.Tracking;

    public async Task<WorkflowRequesterTrackingDto?> GetRequesterTrackingAsync(Guid instanceId, Guid userId)
    {
        var snapshot = await ReadTrackingAsync(instanceId, userId, requesterOnly: true);
        if (snapshot is null)
            return null;

        var (tracking, title, startedAt, pendingTaskId, actionTaskId) = snapshot;
        var entries = tracking.History
            .Where(entry => entry.EventType is WorkflowEventType.InstanceStarted or WorkflowEventType.TaskCompleted
                or WorkflowEventType.InstanceCompleted or WorkflowEventType.InstanceRejected
                or WorkflowEventType.InstanceCancelled or WorkflowEventType.InstanceFailed ||
                entry.EventType == WorkflowEventType.TaskCreated && pendingTaskId.HasValue && entry.TaskId == pendingTaskId)
            .ToList();

        var terminalType = tracking.Status switch
        {
            WorkflowInstanceStatus.Completed => WorkflowEventType.InstanceCompleted,
            WorkflowInstanceStatus.Rejected => WorkflowEventType.InstanceRejected,
            _ => (WorkflowEventType?)null,
        };
        var terminal = entries.LastOrDefault(entry => entry.EventType == terminalType);
        var prior = entries.LastOrDefault(entry => entry.EventType == WorkflowEventType.TaskCompleted);
        var expectedOutcome = terminalType == WorkflowEventType.InstanceRejected
            ? WorkflowTaskOutcome.Rejected : WorkflowTaskOutcome.Approved;
        // Correlate the terminal event with the last decision only; earlier approvals remain separate.
        var decision = terminal is not null && prior?.Outcome == expectedOutcome && prior.CreatedAt <= terminal.CreatedAt
            ? prior : null;
        var activity = entries.Where(entry => entry != decision)
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry == terminal)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new WorkflowActivityDto(entry.EventType, entry.CreatedAt,
                entry == terminal ? decision?.TaskName : entry.TaskName, entry.Outcome, entry.IsDecisionTask))
            .ToList();

        if (activity.All(entry => entry.Type != WorkflowEventType.InstanceStarted))
            activity.Add(new WorkflowActivityDto(WorkflowEventType.InstanceStarted, startedAt));

        return new WorkflowRequesterTrackingDto(
            string.IsNullOrWhiteSpace(title) ? tracking.WorkflowName : title,
            tracking.Status, actionTaskId, decision?.Comment, activity);
    }

    // Staff allowlist authorization is enforced at the MVC entry points.
    public async Task<WorkflowTrackingDto?> GetAuditAsync(Guid instanceId, Guid staffId) =>
        (await ReadTrackingAsync(instanceId, staffId, requesterOnly: false))?.Tracking;

    public async Task<PagedResult<WorkflowRequestDto>> GetAuditRequestsAsync(Guid definitionId, Guid staffId, int page)
    {
        await GetActiveUnitAsync(staffId);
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
            var unitId = await GetActiveUnitAsync(userId);
            var instance = await context.WorkflowInstances.AsNoTracking()
                .Where(instance => instance.Id == instanceId && (!requesterOnly || instance.StartedById == userId))
                .Select(instance => new
                {
                    instance.Id, instance.Status, instance.CurrentNodeId, instance.WorkflowVersion.VersionNumber,
                    instance.WorkflowVersion.BpmnXml, instance.WorkflowVersion.WorkflowDefinition.Name,
                    instance.Mail.Subject, instance.StartedAt, instance.WorkflowVersion.WorkflowDefinitionId,
                }).SingleOrDefaultAsync();
            if (instance is null)
                return null;

            Guid? pendingTaskId = null;
            Guid? actionTaskId = null;
            if (requesterOnly && instance.Status == WorkflowInstanceStatus.Waiting)
            {
                pendingTaskId = await context.WorkflowTasks.AsNoTracking()
                    .Where(task => task.WorkflowInstanceId == instanceId && task.Status == WorkflowTaskStatus.Pending &&
                        task.BpmnElementId == instance.CurrentNodeId)
                    .Select(task => (Guid?)task.Id).SingleOrDefaultAsync();
                if (pendingTaskId.HasValue &&
                    await PendingTasks(userId, unitId).AnyAsync(task => task.Id == pendingTaskId.Value))
                    actionTaskId = pendingTaskId;
            }

            var history = await context.WorkflowHistory.AsNoTracking()
                .Where(entry => entry.WorkflowInstanceId == instance.Id)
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

            var graph = ParseGraph(instance.BpmnXml);
            var timeline = history.Select(entry =>
                entry.EventType == WorkflowEventType.TaskCompleted && entry.BpmnElementId is { } nodeId
                    ? entry with { IsDecisionTask = graph?.IsDecisionTask(nodeId) }
                    : entry
            ).ToArray();
            var tracking = new WorkflowTrackingDto(
                instance.Id, instance.Name, instance.VersionNumber, instance.BpmnXml, instance.Status, instance.CurrentNodeId,
                ElementIds(WorkflowEventType.NodeEntered), ElementIds(WorkflowEventType.TransitionTaken),
                ElementIds(WorkflowEventType.TaskCompleted), timeline
            ) { DefinitionId = instance.WorkflowDefinitionId };
            return new TrackingSnapshot(tracking, instance.Subject, instance.StartedAt, pendingTaskId, actionTaskId);

            string[] ElementIds(WorkflowEventType type) => history
                .Where(entry => entry.EventType == type && entry.BpmnElementId != null)
                .Select(entry => entry.BpmnElementId!).Distinct(StringComparer.Ordinal).ToArray();
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private sealed record TrackingSnapshot(
        WorkflowTrackingDto Tracking, string Subject, DateTime StartedAt, Guid? PendingTaskId, Guid? ActionTaskId);

    public async Task<int> GetPendingCountAsync(Guid userId) =>
        await PendingTasks(userId, await GetActiveUnitAsync(userId)).CountAsync();

    private IQueryable<WorkflowTask> PendingTasks(Guid userId, Guid unitId) =>
        context.WorkflowTasks.AsNoTracking().Where(task =>
            task.Status == WorkflowTaskStatus.Pending &&
            task.WorkflowInstance.Status == WorkflowInstanceStatus.Waiting &&
            task.BpmnElementId == task.WorkflowInstance.CurrentNodeId &&
            (task.AssignedUserId == userId || task.AssignedUnitId == unitId));

    private IQueryable<WorkflowTask> CompletedTasks(Guid userId) => context.WorkflowTasks.AsNoTracking()
        .Where(task => task.Status == WorkflowTaskStatus.Completed && task.CompletedById == userId);

    private async Task<Guid> GetActiveUnitAsync(Guid userId) =>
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
        page = Math.Min(page, Math.Max(1, (int)Math.Ceiling((double)count / pageSize)));
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T>(items, count, page, pageSize);
    }
}

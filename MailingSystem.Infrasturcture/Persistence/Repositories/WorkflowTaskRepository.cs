using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Models;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Projection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence.Repositories;

public class WorkflowTaskRepository(
    AppDbContext context,
    BpmnParser parser,
    IMailService mailService,
    IUserRepository userRepository,
    WorkflowTaskAccess? taskAccess = null
) : IWorkflowTaskRepository
{
    private readonly WorkflowTaskAccess _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);

    private static readonly Expression<Func<WorkflowTask, WorkflowTaskListItemDto>> TaskProjection =
        task => new WorkflowTaskListItemDto(
            task.Id,
            task.WorkflowInstanceId,
            task.WorkflowInstance.MailId,
            task.WorkflowInstance.Mail.Subject,
            task.WorkflowInstance.WorkflowVersion.WorkflowDefinition.Name,
            task.Name,
            task.WorkflowInstance.StartedBy.FullName,
            task.AssignedUser == null ? null : task.AssignedUser.FullName,
            task.AssignedUnit == null ? null : task.AssignedUnit.Name,
            task.Status,
            task.Outcome,
            task.CreatedAt,
            task.CompletedAt
        )
        {
            AssignmentType =
                task.AssignedRoleId != null ? AssignmentType.Role
                : task.AssignedUnitId != null ? AssignmentType.Department
                : AssignmentType.User,
            AssignedRoleName = task.AssignedRole == null ? null : task.AssignedRole.Name,
            RequiresDepartmentManager = task.AssignedUnitId != null && task.AssignedRoleId == null,
        };

    private static readonly Func<WorkflowTask, WorkflowTaskListItemDto> ProjectTask =
        TaskProjection.Compile();

    public async Task<PagedResult<WorkflowTaskListItemDto>> GetPendingTasksAsync(
        Guid userId,
        int page = 1,
        int pageSize = 20,
        WorkflowTaskFilter filter = WorkflowTaskFilter.AllVisible
    )
    {
        await RequireActiveEmployeeAsync(userId);
        var actionable = _taskAccess.GetActionableTasks(userId);
        var assistance = _taskAccess.GetAssistanceTasks(userId);
        var visible = _taskAccess.GetVisiblePendingTasks(userId);
        var query = filter switch
        {
            WorkflowTaskFilter.AllVisible => visible,
            WorkflowTaskFilter.Actionable => actionable,
            WorkflowTaskFilter.DelegatedToMe => actionable.Where(task =>
                task.DelegatedToUserId == userId
            ),
            WorkflowTaskFilter.DelegatedByMe => visible.Where(task =>
                task.Delegations.Any(record =>
                    record.DelegatedById == userId && record.EndedAt == null
                )
            ),
            WorkflowTaskFilter.Assistance => assistance,
            _ => throw new ValidationException("Invalid task filter."),
        };
        var result = await PaginateAsync(
            query
                .OrderByDescending(task => task.CreatedAt)
                .ThenByDescending(task => task.Id)
                .Select(TaskProjection),
            page,
            pageSize
        );

        if (result.Items.Count == 0)
            return result;

        var pageIds = result.Items.Select(task => task.Id).ToArray();
        var assignments = await query
            .Where(task => pageIds.Contains(task.Id))
            .Select(task => new
            {
                task.Id,
                CanComplete = actionable.Any(eligible => eligible.Id == task.Id),
                CanAssist = assistance.Any(eligible => eligible.Id == task.Id),
                task.DelegatedToUserId,
                DelegatedToName = task.DelegatedToUser == null
                    ? null
                    : task.DelegatedToUser.FullName,
                DelegatedByName = task
                    .Delegations.Where(record => record.EndedAt == null)
                    .Select(record => record.DelegatedBy.FullName)
                    .FirstOrDefault(),
            })
            .ToDictionaryAsync(item => item.Id);
        return result with
        {
            Items = result
                .Items.Where(task => assignments.ContainsKey(task.Id))
                .Select(task =>
                {
                    var assignment = assignments[task.Id];
                    return task with
                    {
                        CanComplete = assignment.CanComplete,
                        CanAssist = assignment.CanAssist,
                        IsAssistanceOnly = assignment.CanAssist && !assignment.CanComplete,
                        IsDelegated = assignment.DelegatedToUserId.HasValue,
                        DelegatedByName = assignment.DelegatedByName,
                        DelegatedToName = assignment.DelegatedToName,
                    };
                })
                .ToArray(),
        };
    }

    public async Task<PagedResult<WorkflowTaskListItemDto>> GetCompletedTasksAsync(
        Guid userId,
        int page = 1,
        int pageSize = 20
    )
    {
        await RequireActiveEmployeeAsync(userId);
        var result = await PaginateAsync(
            CompletedTasks(userId)
                .OrderByDescending(task => task.CompletedAt)
                .ThenByDescending(task => task.Id)
                .Select(TaskProjection),
            page,
            pageSize
        );

        // Only approved rows need the pinned graph to distinguish an approval from a completion.
        var approvedIds = result
            .Items.Where(task => task.Outcome == WorkflowTaskOutcome.Approved)
            .Select(task => task.Id)
            .ToArray();
        if (approvedIds.Length == 0)
            return result;

        var taskNodes = await CompletedTasks(userId)
            .Where(task => approvedIds.Contains(task.Id))
            .Select(task => new
            {
                task.Id,
                task.BpmnElementId,
                task.WorkflowInstance.WorkflowVersionId,
            })
            .ToDictionaryAsync(task => task.Id);
        var pinnedVersionIds = taskNodes
            .Values.Select(task => task.WorkflowVersionId)
            .Distinct()
            .ToArray();
        var versions = await context
            .WorkflowVersions.AsNoTracking()
            .Where(version => pinnedVersionIds.Contains(version.Id))
            .Select(version => new { version.Id, version.BpmnXml })
            .ToListAsync();
        var graphs = versions.ToDictionary(
            version => version.Id,
            version => ParseGraph(version.BpmnXml)
        );

        return result with
        {
            Items = result
                .Items.Select(task =>
                    taskNodes.TryGetValue(task.Id, out var node)
                    && graphs.TryGetValue(node.WorkflowVersionId, out var graph)
                        ? task with
                        {
                            IsDecisionTask = graph?.IsDecisionTask(node.BpmnElementId),
                        }
                        : task
                )
                .ToArray(),
        };
    }

    public async Task<WorkflowTaskDetailsDto?> GetTaskAsync(Guid taskId, Guid userId)
    {
        await RequireActiveEmployeeAsync(userId);
        var actionable = _taskAccess.GetActionableTasks(userId);
        var assistance = _taskAccess.GetAssistanceTasks(userId);
        var original = _taskAccess.GetOriginalActionableTasks(userId);
        var result = await _taskAccess
            .GetVisibleTasks(userId)
            .Where(task => task.Id == taskId)
            .Include(task => task.WorkflowInstance)
                .ThenInclude(instance => instance.Mail)
            .Include(task => task.WorkflowInstance)
                .ThenInclude(instance => instance.StartedBy)
            .Include(task => task.WorkflowInstance)
                .ThenInclude(instance => instance.WorkflowVersion)
                    .ThenInclude(version => version.WorkflowDefinition)
            .Include(task => task.AssignedUser)
            .Include(task => task.AssignedUnit)
            .Include(task => task.AssignedRole)
            .Include(task => task.CompletedBy)
            .Select(task => new
            {
                Task = task,
                CanComplete = actionable.Any(eligible => eligible.Id == task.Id),
                CanAssist = assistance.Any(eligible => eligible.Id == task.Id),
                HasOriginalAuthority = original.Any(eligible => eligible.Id == task.Id),
            })
            .SingleOrDefaultAsync();
        if (result is null)
            return null;

        var task = result.Task;
        var mail = await mailService.GetByIdAsync(task.WorkflowInstance.MailId, userId);
        if (mail is null)
            return null;

        var delegations = await context
            .WorkflowTaskDelegations.AsNoTracking()
            .Where(record => record.WorkflowTaskId == taskId)
            .OrderByDescending(record => record.CreatedAt)
            .ThenByDescending(record => record.Id)
            .Select(record => new WorkflowTaskDelegationDto(
                record.Id,
                record.DelegatedById,
                record.DelegatedBy.FullName,
                record.DelegatedToId,
                record.DelegatedTo.FullName,
                record.DelegatedById == userId || record.DelegatedToId == userId
                    ? record.Reason
                    : null,
                record.CreatedAt,
                record.EndedAt,
                record.RevokedAt
            ))
            .ToListAsync();
        var active = delegations.SingleOrDefault(record => record.EndedAt is null);

        var version = task.WorkflowInstance.WorkflowVersion;
        var graph = ParseGraph(version.BpmnXml);
        var isDecisionTask = graph?.IsDecisionTask(task.BpmnElementId);
        IReadOnlyList<WorkflowTaskOutcome> outcomes = (result.CanComplete, isDecisionTask) switch
        {
            (true, true) => [WorkflowTaskOutcome.Approved, WorkflowTaskOutcome.Rejected],
            (true, false)
                when graph!.Nodes.Any(node =>
                    node.Id == task.BpmnElementId && node.Type == WorkflowNodeType.UserTask
                ) => [WorkflowTaskOutcome.Approved],
            _ => [],
        };

        return new WorkflowTaskDetailsDto(
            ProjectTask(task) with
            {
                IsDecisionTask = isDecisionTask,
                IsAssistanceOnly = result.CanAssist && !result.CanComplete,
                IsDelegated = active is not null,
                DelegatedByName = active?.DelegatedByName,
                DelegatedToName = active?.DelegatedToName,
                CanComplete = result.CanComplete,
                CanAssist = result.CanAssist,
            },
            mail,
            task.Version,
            outcomes,
            task.CompletedBy?.FullName,
            task.Comment
        )
        {
            CanComplete = result.CanComplete,
            CanAssist = result.CanAssist,
            CanDelegate =
                result.HasOriginalAuthority && task.DelegatedToUserId is null && active is null,
            CanRevokeDelegation =
                result.HasOriginalAuthority
                && active?.DelegatedById == userId
                && active.DelegatedToId == task.DelegatedToUserId,
            ActiveDelegation = active,
            DelegationHistory = delegations,
        };
    }

    public async Task<IReadOnlyList<UserDto>> GetDelegationCandidatesAsync(
        Guid taskId,
        Guid userId,
        string? query
    )
    {
        var task = _taskAccess
            .GetDelegatableTasks(userId)
            .Where(candidate => candidate.Id == taskId);
        if (!await task.AnyAsync())
            throw new UnauthorizedAccessException("You cannot delegate this task.");

        var eligibleIds = await _taskAccess
            .EligibleDelegates(userId)
            .Where(_ => task.Any())
            .Select(employee => employee.Id)
            .ToListAsync();
        return await userRepository.SearchByIdsAsync(eligibleIds, query);
    }

    public async Task<PagedResult<WorkflowRequestDto>> GetMyRequestsAsync(
        Guid userId,
        int page = 1,
        int pageSize = 20
    )
    {
        await RequireActiveEmployeeAsync(userId);
        var query = context
            .WorkflowInstances.AsNoTracking()
            .Where(instance => instance.StartedById == userId)
            .OrderByDescending(instance => instance.StartedAt)
            .ThenByDescending(instance => instance.Id)
            .Select(instance => new WorkflowRequestDto(
                instance.Id,
                instance.MailId,
                instance.Mail.Subject,
                instance.WorkflowVersion.WorkflowDefinition.Name,
                instance.WorkflowVersion.VersionNumber,
                instance.Status,
                instance
                    .Tasks.Where(task =>
                        task.Status == WorkflowTaskStatus.Pending
                        && task.BpmnElementId == instance.CurrentNodeId
                    )
                    .Select(task => task.Name)
                    .FirstOrDefault(),
                instance.StartedAt,
                instance.CompletedAt
            ));
        return await PaginateAsync(query, page, pageSize);
    }

    public Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId) =>
        GetTrackingAsync(instanceId, userId, requesterOnly: true);

    public async Task<WorkflowRequesterTrackingDto?> GetRequesterTrackingAsync(
        Guid instanceId,
        Guid userId
    )
    {
        var snapshot = await ReadTrackingAsync(instanceId, userId, requesterOnly: true);
        if (snapshot is null)
            return null;
        var mail = await mailService.GetByIdAsync(snapshot.MailId, userId);
        return WorkflowTrackingProjection.BuildRequester(
            BuildTracking(snapshot),
            snapshot.Subject,
            snapshot.StartedAt,
            snapshot.PendingTaskId,
            snapshot.ActionTaskId
        ) with
        {
            Attachments = mail?.Attachments ?? [],
        };
    }

    // Staff allowlist authorization is enforced at the MVC entry points.
    public Task<WorkflowTrackingDto?> GetAuditAsync(Guid instanceId, Guid staffId) =>
        GetTrackingAsync(instanceId, staffId, requesterOnly: false);

    private async Task<WorkflowTrackingDto?> GetTrackingAsync(
        Guid instanceId,
        Guid userId,
        bool requesterOnly
    )
    {
        var snapshot = await ReadTrackingAsync(instanceId, userId, requesterOnly);
        return snapshot is null ? null : BuildTracking(snapshot);
    }

    private WorkflowTrackingDto BuildTracking(TrackingSnapshot snapshot) =>
        WorkflowTrackingProjection.BuildTracking(
            snapshot.Instance,
            snapshot.History,
            ParseGraph(snapshot.Instance.BpmnXml),
            snapshot.Delegations
        );

    public async Task<PagedResult<WorkflowRequestDto>> GetAuditRequestsAsync(
        Guid definitionId,
        Guid staffId,
        int page
    )
    {
        await RequireActiveEmployeeAsync(staffId);
        var query = context
            .WorkflowInstances.AsNoTracking()
            .Where(instance => instance.WorkflowVersion.WorkflowDefinitionId == definitionId)
            .OrderByDescending(instance => instance.StartedAt)
            .ThenByDescending(instance => instance.Id)
            .Select(instance => new WorkflowRequestDto(
                instance.Id,
                instance.MailId,
                instance.Mail.Subject,
                instance.WorkflowVersion.WorkflowDefinition.Name,
                instance.WorkflowVersion.VersionNumber,
                instance.Status,
                null,
                instance.StartedAt,
                instance.CompletedAt
            ));
        return await PaginateAsync(query, page, 20);
    }

    private async Task<TrackingSnapshot?> ReadTrackingAsync(
        Guid instanceId,
        Guid userId,
        bool requesterOnly
    )
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            // A deferred SQLite transaction keeps the instance and history on one read snapshot.
            var connection = (SqliteConnection)context.Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: true);
            await using var enlisted = await context.Database.UseTransactionAsync(transaction);
            await RequireActiveEmployeeAsync(userId);
            var instance = await context
                .WorkflowInstances.AsNoTracking()
                .Where(instance =>
                    instance.Id == instanceId && (!requesterOnly || instance.StartedById == userId)
                )
                .Select(instance => new
                {
                    Metadata = new WorkflowTrackingMetadata(
                        instance.Id,
                        instance.WorkflowVersion.WorkflowDefinitionId,
                        instance.WorkflowVersion.WorkflowDefinition.Name,
                        instance.WorkflowVersion.VersionNumber,
                        instance.WorkflowVersion.BpmnXml,
                        instance.Status,
                        instance.CurrentNodeId
                    ),
                    instance.MailId,
                    instance.Mail.Subject,
                    instance.StartedAt,
                })
                .SingleOrDefaultAsync();
            if (instance is null)
                return null;

            Guid? pendingTaskId = null;
            Guid? actionTaskId = null;
            if (requesterOnly && instance.Metadata.Status == WorkflowInstanceStatus.Waiting)
            {
                var pendingForActor = _taskAccess.GetActionableTasks(userId);
                var pending = await _taskAccess
                    .GetCurrentPendingTasks()
                    .Where(task => task.WorkflowInstanceId == instanceId)
                    .Select(task => new
                    {
                        task.Id,
                        CanAct = pendingForActor.Any(eligible => eligible.Id == task.Id),
                    })
                    .SingleOrDefaultAsync();
                pendingTaskId = pending?.Id;
                actionTaskId = pending is { CanAct: true } ? pending.Id : null;
            }

            var history = await context
                .WorkflowHistory.AsNoTracking()
                .Where(entry => entry.WorkflowInstanceId == instanceId)
                .OrderBy(entry => entry.CreatedAt)
                .ThenBy(entry => entry.Id)
                .Select(entry => new WorkflowHistoryDto(
                    entry.Id,
                    entry.EventType,
                    entry.BpmnElementId,
                    entry.WorkflowTaskId,
                    entry.PerformedBy == null ? null : entry.PerformedBy.FullName,
                    entry.Description,
                    entry.CreatedAt,
                    entry.WorkflowTask == null ? null : entry.WorkflowTask.Name,
                    entry.EventType == WorkflowEventType.TaskCompleted && entry.WorkflowTask != null
                        ? entry.WorkflowTask.Outcome
                        : null,
                    entry.EventType == WorkflowEventType.TaskCompleted && entry.WorkflowTask != null
                        ? entry.WorkflowTask.Comment
                        : null
                ))
                .ToListAsync();
            var delegations = history.Any(entry =>
                entry.EventType == WorkflowEventType.TaskDelegated
            )
                ? await context
                    .WorkflowTaskDelegations.AsNoTracking()
                    .Where(record => record.WorkflowTask.WorkflowInstanceId == instanceId)
                    .Select(record => new WorkflowDelegationTimelineRecord(
                        record.WorkflowTaskId,
                        new WorkflowDelegationParticipantsDto(
                            record.DelegatedBy.FullName,
                            record.DelegatedTo.FullName
                        ),
                        record.CreatedAt,
                        record.EndedAt,
                        record.RevokedAt
                    ))
                    .ToListAsync()
                : [];
            await transaction.CommitAsync();

            return new TrackingSnapshot(
                instance.Metadata,
                history,
                delegations,
                instance.MailId,
                instance.Subject,
                instance.StartedAt,
                pendingTaskId,
                actionTaskId
            );
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private sealed record TrackingSnapshot(
        WorkflowTrackingMetadata Instance,
        IReadOnlyList<WorkflowHistoryDto> History,
        IReadOnlyList<WorkflowDelegationTimelineRecord> Delegations,
        Guid MailId,
        string Subject,
        DateTime StartedAt,
        Guid? PendingTaskId,
        Guid? ActionTaskId
    );

    public async Task<int> GetPendingCountAsync(Guid userId)
    {
        await RequireActiveEmployeeAsync(userId);
        return await _taskAccess.GetActionableTasks(userId).CountAsync();
    }

    private IQueryable<WorkflowTask> CompletedTasks(Guid userId) =>
        _taskAccess.GetCompletedTasks(userId);

    private async Task RequireActiveEmployeeAsync(Guid userId)
    {
        if (!await context.Users.AnyAsync(user => user.Id == userId && user.IsActive))
            throw new UnauthorizedAccessException("Invalid or inactive employee.");
    }

    private WorkflowGraph? ParseGraph(string xml)
    {
        parser.Validate(xml, out var graph);
        return graph;
    }

    private static async Task<PagedResult<T>> PaginateAsync<T>(
        IQueryable<T> query,
        int page,
        int pageSize
    )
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

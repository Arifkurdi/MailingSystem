using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows.Models;
using MailingSystem.Infrastructure.Workflows.Parsing;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Workflows.Execution;

public class WorkflowEngine(
    AppDbContext context,
    BpmnParser parser,
    INotificationService? notificationService = null,
    WorkflowTaskAccess? taskAccess = null
) : IWorkflowEngine
{
    private readonly INotificationService _notificationService = notificationService
        ?? new NotificationService(
            new NotificationRepository(context, taskAccess ?? new WorkflowTaskAccess(context))
        );
    private readonly WorkflowTaskAccess _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);

    public Task<WorkflowExecutionResult> StartAsync(Guid userId, StartWorkflowDto dto) =>
        ExecuteAsync(() => StartCoreAsync(userId, dto), joinExistingTransaction: true);

    private async Task<WorkflowExecutionResult> StartCoreAsync(Guid userId, StartWorkflowDto dto)
    {
        await GetActiveUserAsync(userId);
        var selectedVersionId = dto.WorkflowVersionId;

        var mail = await context
            .Mails.AsNoTracking()
            .SingleOrDefaultAsync(mail =>
                mail.Id == dto.MailId && mail.SenderId == userId && mail.Status == MailStatus.Sent
            );
        if (mail is null)
            throw new KeyNotFoundException("Correspondence not found.");

        if (mail.SelectedWorkflowVersionId != selectedVersionId)
            throw new ValidationException(
                "The selected workflow does not match the correspondence."
            );

        var version = await context
            .WorkflowVersions.AsNoTracking()
            .Include(version => version.WorkflowDefinition)
            .SingleOrDefaultAsync(version => version.Id == selectedVersionId);
        if (version is null)
            throw new KeyNotFoundException("Workflow version not found.");

        if (
            version.Status != WorkflowVersionStatus.Published
            || !version.WorkflowDefinition.IsActive
        )
            throw new ValidationException(
                "The selected workflow version is unavailable. Choose a published workflow version."
            );

        if (await context.WorkflowInstances.AnyAsync(instance => instance.MailId == dto.MailId))
            throw new ValidationException("This correspondence already has a workflow.");

        var graph = parser.Parse(version.BpmnXml);

        var instance = new WorkflowInstance
        {
            MailId = dto.MailId,
            WorkflowVersionId = version.Id,
            StartedById = userId,
            CurrentNodeId = graph.StartNode.Id,
        };
        context.WorkflowInstances.Add(instance);
        AddHistory(
            instance,
            WorkflowEventType.InstanceStarted,
            graph.StartNode.Id,
            performedById: userId,
            description: "Workflow started."
        );

        var nextTask = await AdvanceAsync(instance, graph, graph.StartNode);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (SqliteWriteConflict.IsDuplicateWorkflowStart(error))
        {
            throw new ValidationException("This correspondence already has a workflow.", error);
        }

        return BuildResult(instance, nextTask);
    }

    public Task<WorkflowExecutionResult> CompleteTaskAsync(
        Guid taskId,
        Guid userId,
        CompleteWorkflowTaskDto dto
    ) => ExecuteAsync(() => CompleteTaskCoreAsync(taskId, userId, dto));

    public Task DelegateTaskAsync(Guid taskId, Guid userId, DelegateTaskDto dto) =>
        ExecuteAsync(async () =>
        {
            var task = await LoadTaskAsync(taskId);
            if (
                !await _taskAccess
                    .GetOriginalActionableTasks(userId)
                    .AnyAsync(eligible => eligible.Id == taskId)
            )
                throw new UnauthorizedAccessException("You cannot delegate this task.");

            EnsurePendingTask(task, dto.Version);
            if (await GetActiveDelegationAsync(task) is not null)
                throw new ValidationException("This task already has an active delegation.");

            if (dto.DelegateUserId == Guid.Empty || dto.DelegateUserId == userId)
                throw new ValidationException("Invalid delegate.");
            if (dto.Reason?.Length > 2000)
                throw new ValidationException("The delegation reason is too long.");

            var candidate = await _taskAccess
                .EligibleDelegates(userId)
                .SingleOrDefaultAsync(user => user.Id == dto.DelegateUserId)
                ?? throw new ValidationException(
                    "The delegate must be an active employee in your department."
                );

            task.DelegatedToUserId = candidate.Id;
            task.Version = Guid.NewGuid();
            context.WorkflowTaskDelegations.Add(
                new WorkflowTaskDelegation
                {
                    WorkflowTaskId = task.Id,
                    DelegatedById = userId,
                    DelegatedToId = candidate.Id,
                    Reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim(),
                }
            );
            AddHistory(
                task.WorkflowInstance,
                WorkflowEventType.TaskDelegated,
                task.BpmnElementId,
                task.Id,
                userId,
                $"Task delegated to {candidate.FullName}."
            );
            await AddDelegationNotificationAsync(
                task,
                candidate.Id,
                userId,
                NotificationType.WorkflowTaskDelegated
            );
            await QueueOriginalAssignmentRefreshAsync(task);

            try
            {
                await context.SaveChangesAsync();
            }
            catch (DbUpdateException error)
                when (SqliteWriteConflict.IsCompetingDelegationInsert(error))
            {
                throw new DbUpdateConcurrencyException(
                    "Another employee has delegated this task.",
                    error
                );
            }
        });

    public Task RevokeDelegationAsync(Guid taskId, Guid userId, RevokeDelegationDto dto) =>
        ExecuteAsync(async () =>
        {
            var task = await LoadTaskAsync(taskId);
            if (
                !await _taskAccess
                    .GetOriginalActionableTasks(userId)
                    .AnyAsync(eligible => eligible.Id == taskId)
            )
                throw new UnauthorizedAccessException("You cannot revoke this delegation.");

            var delegation = await GetActiveDelegationAsync(task);
            if (delegation is null || delegation.DelegatedById != userId)
                throw new UnauthorizedAccessException("You cannot revoke this delegation.");

            EnsurePendingTask(task, dto.Version);
            var now = DateTime.UtcNow;
            delegation.RevokedAt = now;
            EndDelegation(task, delegation, now);
            task.Version = Guid.NewGuid();
            AddHistory(
                task.WorkflowInstance,
                WorkflowEventType.TaskDelegationRevoked,
                task.BpmnElementId,
                task.Id,
                userId,
                "Task delegation revoked."
            );
            await AddDelegationNotificationAsync(
                task,
                delegation.DelegatedToId,
                userId,
                NotificationType.WorkflowTaskDelegationRevoked
            );
            await QueueOriginalAssignmentRefreshAsync(task);
            await context.SaveChangesAsync();
        });

    private async Task<WorkflowExecutionResult> CompleteTaskCoreAsync(
        Guid taskId,
        Guid userId,
        CompleteWorkflowTaskDto dto
    )
    {
        await GetActiveUserAsync(userId);
        var task = await LoadTaskAsync(taskId);

        var authorized =
            task.Status == WorkflowTaskStatus.Pending && WorkflowTaskAccess.IsAtCurrentNode(task)
                ? await _taskAccess.CanCompleteAsync(task.Id, userId)
                : await _taskAccess.IsAssignedAsync(task.Id, userId);
        if (!authorized)
            throw new UnauthorizedAccessException("You are not authorized to complete this task.");

        EnsurePendingTask(task, dto.Version);
        return await CompleteCurrentTaskAsync(task, userId, dto.Outcome, dto.Comment);
    }

    private async Task<WorkflowTask> LoadTaskAsync(Guid taskId) =>
        await context
            .WorkflowTasks.Include(task => task.WorkflowInstance)
                .ThenInclude(instance => instance.WorkflowVersion)
            .SingleOrDefaultAsync(task => task.Id == taskId)
        ?? throw new KeyNotFoundException("Workflow task not found.");

    private static void EnsurePendingTask(WorkflowTask task, Guid expectedVersion)
    {
        if (task.Version != expectedVersion)
            throw new DbUpdateConcurrencyException("The task has been modified.");

        if (task.Status != WorkflowTaskStatus.Pending)
            throw new ValidationException("The task is no longer pending.");

        if (
            !WorkflowTaskAccess.IsAtCurrentNode(task)
            || task.WorkflowInstance.WorkflowVersion.Status
                is not (WorkflowVersionStatus.Published or WorkflowVersionStatus.Superseded)
        )
            throw new InvalidOperationException("Invalid workflow execution state.");
    }

    private async Task<WorkflowTaskDelegation?> GetActiveDelegationAsync(WorkflowTask task)
    {
        var delegation = await context.WorkflowTaskDelegations.SingleOrDefaultAsync(record =>
            record.WorkflowTaskId == task.Id && record.EndedAt == null
        );
        if (delegation?.DelegatedToId != task.DelegatedToUserId)
            throw new InvalidOperationException("Inconsistent delegation state.");

        return delegation;
    }

    private static void EndDelegation(
        WorkflowTask task,
        WorkflowTaskDelegation delegation,
        DateTime endedAt
    )
    {
        delegation.EndedAt = endedAt;
        task.DelegatedToUserId = null;
    }

    private async Task<WorkflowExecutionResult> CompleteCurrentTaskAsync(
        WorkflowTask task,
        Guid completedById,
        WorkflowTaskOutcome outcome,
        string? comment
    )
    {
        var instance = task.WorkflowInstance;

        if (!Enum.IsDefined(outcome))
            throw new ValidationException("Invalid task outcome.");

        if (comment?.Length > 2000)
            throw new ValidationException("The comment is too long.");

        var graph = parser.Parse(instance.WorkflowVersion.BpmnXml);
        var node = graph.GetNode(task.BpmnElementId);
        if (node.Type != WorkflowNodeType.UserTask)
            throw new InvalidOperationException("Invalid workflow task node.");

        var flow = graph.GetUnconditionalFlow(node.Id);
        if (outcome == WorkflowTaskOutcome.Rejected && !graph.IsDecisionTask(node.Id))
            throw new ValidationException("This task only supports completion.");

        var now = DateTime.UtcNow;
        if (task.DelegatedToUserId is not null)
        {
            var delegation = (await GetActiveDelegationAsync(task))!;
            EndDelegation(task, delegation, now);
            await AddDelegationNotificationAsync(
                task,
                delegation.DelegatedById,
                completedById,
                NotificationType.DelegatedTaskCompleted
            );
            _notificationService.QueueRefresh([completedById]);
        }
        else
        {
            await QueueOriginalAssignmentRefreshAsync(task);
        }

        task.Status = WorkflowTaskStatus.Completed;
        task.Outcome = outcome;
        task.Comment = comment?.Trim();
        task.CompletedById = completedById;
        task.CompletedAt = now;
        task.Version = Guid.NewGuid();
        instance.Status = WorkflowInstanceStatus.Running;
        instance.Version = Guid.NewGuid();
        AddHistory(
            instance,
            WorkflowEventType.TaskCompleted,
            node.Id,
            task.Id,
            completedById,
            $"Task completed: {outcome}."
        );

        // Release the pending-task index entry before a successor can be inserted.
        await context.SaveChangesAsync();

        var nextTask = await AdvanceAsync(
            instance,
            graph,
            TakeTransition(instance, graph, flow),
            outcome
        );
        await context.SaveChangesAsync();

        return BuildResult(instance, nextTask);
    }

    private Task ExecuteAsync(Func<Task> operation) =>
        ExecuteAsync(async () =>
        {
            await operation();
            return true;
        });

    private async Task<TResult> ExecuteAsync<TResult>(
        Func<Task<TResult>> operation,
        bool joinExistingTransaction = false
    )
    {
        var ownsTransaction =
            !joinExistingTransaction || context.Database.CurrentTransaction is null;

        try
        {
            if (!ownsTransaction)
                return await operation();

            await using var transaction = await context.Database.BeginTransactionAsync();
            var result = await operation();
            await transaction.CommitAsync();
            await _notificationService.PublishCommittedAsync();
            return result;
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException(
                "Workflow execution is busy. Retry the operation.",
                error
            );
        }
        finally
        {
            if (ownsTransaction)
                _notificationService.ClearPending();
        }
    }

    private async Task QueueOriginalAssignmentRefreshAsync(WorkflowTask task)
    {
        var employees = await _taskAccess
            .GetOriginalEligibleUsers(task)
            .Select(user => user.Id)
            .ToListAsync();
        _notificationService.QueueRefresh(employees);
    }

    private async Task AddDelegationNotificationAsync(
        WorkflowTask task,
        Guid recipientId,
        Guid actorId,
        NotificationType type
    )
    {
        var mailId = task.WorkflowInstance.MailId;
        var subject = await context
            .Mails.Where(mail => mail.Id == mailId)
            .Select(mail => mail.Subject)
            .SingleAsync();
        _notificationService.AddNotifications([
            new Notification
            {
                UserId = recipientId,
                ActorId = actorId,
                Type = type,
                Subject = subject,
                MailId = mailId,
                WorkflowInstanceId = task.WorkflowInstanceId,
                WorkflowTaskId = task.Id,
            },
        ]);
    }

    private async Task<WorkflowTask?> AdvanceAsync(
        WorkflowInstance instance,
        WorkflowGraph graph,
        WorkflowNode node,
        WorkflowTaskOutcome? decision = null
    )
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(node.Id))
        {
            instance.CurrentNodeId = node.Id;
            AddHistory(instance, WorkflowEventType.NodeEntered, node.Id);

            switch (node.Type)
            {
                case WorkflowNodeType.StartEvent:
                    node = TakeTransition(instance, graph, graph.GetUnconditionalFlow(node.Id));
                    break;
                case WorkflowNodeType.UserTask:
                    var task = await CreateTaskAsync(instance, node);
                    instance.Status = WorkflowInstanceStatus.Waiting;
                    return task;
                case WorkflowNodeType.ExclusiveGateway:
                    node = TakeTransition(
                        instance,
                        graph,
                        graph.ResolveGatewayFlow(node.Id, decision)
                    );
                    decision = null;
                    break;
                case WorkflowNodeType.EndEvent:
                    await CompleteInstanceAsync(instance, node);
                    return null;
                default:
                    throw new InvalidOperationException($"Unsupported node type: {node.Type}.");
            }
        }

        throw new InvalidOperationException($"Unexpected execution cycle at '{node.Id}'.");
    }

    private WorkflowNode TakeTransition(
        WorkflowInstance instance,
        WorkflowGraph graph,
        SequenceFlow flow
    )
    {
        AddHistory(
            instance,
            WorkflowEventType.TransitionTaken,
            flow.Id,
            description: $"{flow.SourceId} -> {flow.TargetId}"
        );
        return graph.GetNode(flow.TargetId);
    }

    private async Task GetActiveUserAsync(Guid userId)
    {
        if (!await context.Users.AnyAsync(user => user.Id == userId && user.IsActive))
            throw new UnauthorizedAccessException("Invalid or inactive employee.");
    }

    private async Task<WorkflowTask> CreateTaskAsync(WorkflowInstance instance, WorkflowNode node)
    {
        var assignment = node.Assignment
            ?? throw new InvalidOperationException($"Task '{node.Id}' has no assignment.");
        var recipients = await _taskAccess
            .EligibleUsers(assignment)
            .Select(employee => employee.Id)
            .ToListAsync();
        if (recipients.Count == 0)
            throw new ValidationException(
                assignment.Type switch
                {
                    AssignmentType.User => "The assigned employee is unavailable.",
                    AssignmentType.Department =>
                        "The assigned department has no eligible employees.",
                    _ => $"The assigned role has no eligible employees for task '{node.Name}'.",
                }
            );

        var task = new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            BpmnElementId = node.Id,
            Name = node.Name,
            AssignedUserId = assignment.UserId,
            AssignedUnitId = assignment.DepartmentId,
            AssignedRoleId = assignment.RoleId,
        };

        context.WorkflowTasks.Add(task);
        await AddTaskNotificationsAsync(instance, task, recipients);
        AddHistory(
            instance,
            WorkflowEventType.TaskCreated,
            node.Id,
            task.Id,
            description: "Task assigned."
        );
        return task;
    }

    private async Task CompleteInstanceAsync(WorkflowInstance instance, WorkflowNode node)
    {
        var (status, eventType) = node.EndOutcome switch
        {
            WorkflowTaskOutcome.Approved => (
                WorkflowInstanceStatus.Completed,
                WorkflowEventType.InstanceCompleted
            ),
            WorkflowTaskOutcome.Rejected => (
                WorkflowInstanceStatus.Rejected,
                WorkflowEventType.InstanceRejected
            ),
            _ => throw new InvalidOperationException("End event has no valid outcome."),
        };
        instance.Status = status;
        instance.CompletedAt = DateTime.UtcNow;
        await AddWorkflowOutcomeNotificationAsync(instance);
        AddHistory(instance, eventType, node.Id, description: $"Workflow {status}.");
    }

    private void AddHistory(
        WorkflowInstance instance,
        WorkflowEventType eventType,
        string elementId,
        Guid? taskId = null,
        Guid? performedById = null,
        string? description = null
    ) =>
        context.WorkflowHistory.Add(
            new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowTaskId = taskId,
                PerformedById = performedById,
                BpmnElementId = elementId,
                EventType = eventType,
                Description = description,
            }
        );

    private async Task AddWorkflowOutcomeNotificationAsync(WorkflowInstance instance)
    {
        var type = instance.Status switch
        {
            WorkflowInstanceStatus.Completed => NotificationType.WorkflowCompleted,

            WorkflowInstanceStatus.Rejected => NotificationType.WorkflowCancelled,

            _ => throw new InvalidOperationException(
                "Instance is not in a supported terminal state."
            ),
        };

        var subject = await context
            .Mails.Where(m => m.Id == instance.MailId)
            .Select(m => m.Subject)
            .SingleAsync();

        _notificationService.AddNotifications(
            new[]
            {
                new Notification
                {
                    UserId = instance.StartedById,
                    Type = type,
                    Subject = subject,
                    MailId = instance.MailId,
                    WorkflowInstanceId = instance.Id,
                },
            }
        );
    }

    private async Task AddTaskNotificationsAsync(
        WorkflowInstance instance,
        WorkflowTask task,
        IReadOnlyList<Guid> recipientIds
    )
    {
        var subject = await context
            .Mails.Where(m => m.Id == instance.MailId)
            .Select(m => m.Subject)
            .SingleAsync();

        var notifications = recipientIds.Select(id => new Notification
        {
            UserId = id,
            Type = NotificationType.WorkflowTaskAssigned,
            Subject = subject,
            MailId = instance.MailId,
            WorkflowInstanceId = instance.Id,
            WorkflowTaskId = task.Id,
        });

        _notificationService.AddNotifications(notifications);
    }

    private static WorkflowExecutionResult BuildResult(
        WorkflowInstance instance,
        WorkflowTask? nextTask
    ) => new(instance.Id, instance.Status, instance.CurrentNodeId, nextTask?.Id);
}

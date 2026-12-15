using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Workflows;

public class WorkflowEngine(AppDbContext context, BpmnParser parser) : IWorkflowEngine
{
    public Task<WorkflowExecutionResult> StartAsync(Guid userId, StartWorkflowDto dto) =>
        ExecuteAsync(() => StartCoreAsync(userId, dto), joinExistingTransaction: true);

    private async Task<WorkflowExecutionResult> StartCoreAsync(Guid userId, StartWorkflowDto dto)
    {
        await GetActiveUserAsync(userId);
        var selectedVersionId = dto.WorkflowVersionId;

        var mail = await context.Mails.AsNoTracking().SingleOrDefaultAsync(mail =>
            mail.Id == dto.MailId && mail.SenderId == userId && mail.Status == MailStatus.Sent
        );
        if (mail is null)
            throw new KeyNotFoundException("Correspondence not found.");

        if (mail.SelectedWorkflowVersionId != selectedVersionId)
            throw new ValidationException("The selected workflow does not match the correspondence.");

        var version = await context.WorkflowVersions.AsNoTracking()
            .Include(version => version.WorkflowDefinition)
            .SingleOrDefaultAsync(version => version.Id == selectedVersionId);
        if (version is null)
            throw new KeyNotFoundException("Workflow version not found.");

        if (version.Status != WorkflowVersionStatus.Published || !version.WorkflowDefinition.IsActive)
            throw new ValidationException("The selected workflow version is unavailable. Choose a published workflow version.");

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
        AddHistory(instance, WorkflowEventType.InstanceStarted, graph.StartNode.Id,
            performedById: userId, description: "Workflow started.");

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

    public Task<WorkflowExecutionResult> CompleteTaskAsync(Guid taskId, Guid userId, CompleteWorkflowTaskDto dto) =>
        ExecuteAsync(() => CompleteTaskCoreAsync(taskId, userId, dto));

    private async Task<WorkflowExecutionResult> CompleteTaskCoreAsync(Guid taskId, Guid userId, CompleteWorkflowTaskDto dto)
    {
        var user = await GetActiveUserAsync(userId);
        var task = await context.WorkflowTasks
            .Include(task => task.WorkflowInstance)
            .ThenInclude(instance => instance.WorkflowVersion)
            .SingleOrDefaultAsync(task => task.Id == taskId);
        if (task is null)
            throw new KeyNotFoundException("Workflow task not found.");

        if (!WorkflowTaskEligibility.IsAssignedTo(task, user))
            throw new UnauthorizedAccessException("You are not authorized to complete this task.");

        var expectedConcurrencyToken = dto.Version;
        if (task.Version != expectedConcurrencyToken)
            throw new DbUpdateConcurrencyException("The task has been modified.");

        if (task.Status != WorkflowTaskStatus.Pending)
            throw new ValidationException("The task is no longer pending.");

        return await CompleteCurrentTaskAsync(task, userId, dto.Outcome, dto.Comment);
    }

    private async Task<WorkflowExecutionResult> CompleteCurrentTaskAsync(
        WorkflowTask task, Guid completedById, WorkflowTaskOutcome outcome, string? comment)
    {
        var instance = task.WorkflowInstance;
        if (!WorkflowTaskEligibility.IsAtCurrentNode(task) ||
            instance.WorkflowVersion.Status is not (WorkflowVersionStatus.Published or WorkflowVersionStatus.Superseded))
            throw new InvalidOperationException("Invalid workflow execution state.");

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

        task.Status = WorkflowTaskStatus.Completed;
        task.Outcome = outcome;
        task.Comment = comment?.Trim();
        task.CompletedById = completedById;
        task.CompletedAt = DateTime.UtcNow;
        task.Version = Guid.NewGuid();
        instance.Status = WorkflowInstanceStatus.Running;
        instance.Version = Guid.NewGuid();
        AddHistory(instance, WorkflowEventType.TaskCompleted, node.Id,
            task.Id, completedById, $"Task completed: {outcome}.");

        // Release the pending-task index entry before a successor can be inserted.
        await context.SaveChangesAsync();

        var nextTask = await AdvanceAsync(instance, graph, TakeTransition(instance, graph, flow), outcome);
        await context.SaveChangesAsync();

        return BuildResult(instance, nextTask);
    }

    private async Task<WorkflowExecutionResult> ExecuteAsync(
        Func<Task<WorkflowExecutionResult>> operation,
        bool joinExistingTransaction = false
    )
    {
        try
        {
            if (joinExistingTransaction && context.Database.CurrentTransaction is not null)
                return await operation();

            await using var transaction = await context.Database.BeginTransactionAsync();
            var result = await operation();
            await transaction.CommitAsync();
            return result;
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException("Workflow execution is busy. Retry the operation.", error);
        }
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
                    node = TakeTransition(instance, graph, graph.ResolveGatewayFlow(node.Id, decision));
                    decision = null;
                    break;
                case WorkflowNodeType.EndEvent:
                    CompleteInstance(instance, node);
                    return null;
                default:
                    throw new InvalidOperationException($"Unsupported node type: {node.Type}.");
            }
        }

        throw new InvalidOperationException($"Unexpected execution cycle at '{node.Id}'.");
    }

    private WorkflowNode TakeTransition(WorkflowInstance instance, WorkflowGraph graph, SequenceFlow flow)
    {
        AddHistory(instance, WorkflowEventType.TransitionTaken, flow.Id,
            description: $"{flow.SourceId} -> {flow.TargetId}");
        return graph.GetNode(flow.TargetId);
    }

    private async Task<User> GetActiveUserAsync(Guid userId) =>
        await context.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId && user.IsActive)
        ?? throw new UnauthorizedAccessException("Invalid or inactive employee.");

    private async Task<WorkflowTask> CreateTaskAsync(WorkflowInstance instance, WorkflowNode node)
    {
        var assignment = node.Assignment ?? throw new InvalidOperationException($"Task '{node.Id}' has no assignment.");
        var target = Guid.Parse(assignment.Target);
        var task = new WorkflowTask
        {
            WorkflowInstanceId = instance.Id,
            BpmnElementId = node.Id,
            Name = node.Name,
        };

        switch (assignment.Type)
        {
            case AssignmentType.User:
                if (!await context.Users.AnyAsync(user => user.Id == target && user.IsActive))
                    throw new ValidationException("The assigned employee is unavailable.");
                task.AssignedUserId = target;
                break;
            case AssignmentType.Department:
                if (!await context.Users.AnyAsync(user => user.OrganizationalUnitId == target && user.IsActive))
                    throw new ValidationException("The assigned department has no eligible employees.");
                task.AssignedUnitId = target;
                break;
            default:
                throw new ValidationException("Unsupported task assignment.");
        }

        context.WorkflowTasks.Add(task);
        AddHistory(instance, WorkflowEventType.TaskCreated, node.Id, task.Id, description: "Task assigned.");
        return task;
    }

    private void CompleteInstance(WorkflowInstance instance, WorkflowNode node)
    {
        var (status, eventType) = node.EndOutcome switch
        {
            WorkflowTaskOutcome.Approved => (WorkflowInstanceStatus.Completed, WorkflowEventType.InstanceCompleted),
            WorkflowTaskOutcome.Rejected => (WorkflowInstanceStatus.Rejected, WorkflowEventType.InstanceRejected),
            _ => throw new InvalidOperationException("End event has no valid outcome."),
        };
        instance.Status = status;
        instance.CompletedAt = DateTime.UtcNow;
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
        context.WorkflowHistory.Add(new WorkflowHistory
        {
            WorkflowInstanceId = instance.Id,
            WorkflowTaskId = taskId,
            PerformedById = performedById,
            BpmnElementId = elementId,
            EventType = eventType,
            Description = description,
        });

    private static WorkflowExecutionResult BuildResult(WorkflowInstance instance, WorkflowTask? nextTask) =>
        new(instance.Id, instance.Status, instance.CurrentNodeId, nextTask?.Id);
}

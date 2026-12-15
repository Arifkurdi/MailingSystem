using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Workflows.Models;

namespace MailingSystem.Infrastructure.Workflows;

internal sealed record WorkflowTrackingMetadata(
    Guid InstanceId, Guid DefinitionId, string WorkflowName, int VersionNumber, string BpmnXml,
    WorkflowInstanceStatus Status, string? CurrentNodeId);

internal static class WorkflowTrackingProjection
{
    public static WorkflowTrackingDto BuildTracking(
        WorkflowTrackingMetadata instance, IReadOnlyList<WorkflowHistoryDto> history, WorkflowGraph? graph)
    {
        var timeline = history.Select(entry =>
            entry.EventType == WorkflowEventType.TaskCompleted && entry.BpmnElementId is { } nodeId
                ? entry with { IsDecisionTask = graph?.IsDecisionTask(nodeId) }
                : entry
        ).ToArray();
        return new WorkflowTrackingDto(
            instance.InstanceId, instance.WorkflowName, instance.VersionNumber, instance.BpmnXml,
            instance.Status, instance.CurrentNodeId, ElementIds(WorkflowEventType.NodeEntered),
            ElementIds(WorkflowEventType.TransitionTaken), ElementIds(WorkflowEventType.TaskCompleted), timeline
        ) { DefinitionId = instance.DefinitionId };

        string[] ElementIds(WorkflowEventType type) => history
            .Where(entry => entry.EventType == type && entry.BpmnElementId != null)
            .Select(entry => entry.BpmnElementId!).Distinct(StringComparer.Ordinal).ToArray();
    }

    public static WorkflowRequesterTrackingDto BuildRequester(
        WorkflowTrackingDto tracking, string subject, DateTime startedAt, Guid? pendingTaskId, Guid? actionTaskId)
    {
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
            string.IsNullOrWhiteSpace(subject) ? tracking.WorkflowName : subject,
            tracking.Status, actionTaskId, decision?.Comment, activity);
    }
}

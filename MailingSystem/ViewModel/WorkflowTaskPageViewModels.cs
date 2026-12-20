using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace MailingSystem.ViewModel;

public record WorkflowTaskPageViewModel(
    PagedResult<WorkflowTaskListItemDto> Tasks, bool Completed, WorkflowTaskFilter Filter = WorkflowTaskFilter.AllVisible);

public record WorkflowPaginationViewModel(
    int Page, int TotalPages, string Action, bool? Completed = null, WorkflowTaskFilter? Filter = null
);

public static class WorkflowTaskLabels
{
    public static string Filter(WorkflowTaskFilter filter) => filter switch
    {
        WorkflowTaskFilter.Actionable => "ActionableTasks",
        WorkflowTaskFilter.DelegatedToMe => "DelegatedToMe",
        WorkflowTaskFilter.DelegatedByMe => "DelegatedByMe",
        WorkflowTaskFilter.Assistance => "AssistanceTasks",
        _ => "AllVisibleTasks",
    };

    public static string Outcome(WorkflowTaskOutcome? outcome, bool? isDecisionTask) => outcome switch
    {
        WorkflowTaskOutcome.Rejected => "WorkflowTaskRejected",
        WorkflowTaskOutcome.Approved when isDecisionTask == true => "WorkflowTaskApproved",
        _ => "WorkflowTaskCompleted",
    };
}

public static class WorkflowRequesterLabels
{
    public static string Activity(WorkflowActivityDto entry) => entry.Type switch
    {
        WorkflowEventType.TaskCreated => "RequesterTrackingWaitingForReview",
        WorkflowEventType.TaskCompleted => WorkflowTaskLabels.Outcome(entry.Outcome, entry.IsDecisionTask),
        _ => $"WorkflowEvent{entry.Type}",
    };

    public static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);
}

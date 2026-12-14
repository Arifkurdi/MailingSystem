using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace MailingSystem.ViewModel;

public record WorkflowTaskPageViewModel(PagedResult<WorkflowTaskListItemDto> Tasks, bool Completed);

public record WorkflowPaginationViewModel(
    int Page, int TotalPages, string Action, bool? Completed = null
);

public static class WorkflowTaskLabels
{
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

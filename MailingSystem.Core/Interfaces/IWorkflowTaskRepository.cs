using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Interfaces;

public interface IWorkflowTaskRepository
{
    Task<PagedResult<WorkflowTaskListItemDto>> GetPendingTasksAsync(Guid userId, int page, int pageSize, WorkflowTaskFilter filter);
    Task<PagedResult<WorkflowTaskListItemDto>> GetCompletedTasksAsync(Guid userId, int page, int pageSize);
    Task<WorkflowTaskDetailsDto?> GetTaskAsync(Guid taskId, Guid userId);
    Task<PagedResult<WorkflowRequestDto>> GetMyRequestsAsync(Guid userId, int page, int pageSize);
    Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId);
    Task<WorkflowRequesterTrackingDto?> GetRequesterTrackingAsync(Guid instanceId, Guid userId);
    Task<WorkflowTrackingDto?> GetAuditAsync(Guid instanceId, Guid staffId);
    Task<PagedResult<WorkflowRequestDto>> GetAuditRequestsAsync(Guid definitionId, Guid staffId, int page);
    Task<int> GetPendingCountAsync(Guid userId);
    Task<IReadOnlyList<UserDto>> GetDelegationCandidatesAsync(Guid taskId, Guid userId, string? query);
}

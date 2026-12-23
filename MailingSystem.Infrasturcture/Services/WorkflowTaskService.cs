using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;

namespace MailingSystem.Infrastructure.Services;

public class WorkflowTaskService(IWorkflowTaskRepository repository) : IWorkflowTaskService
{
    public Task<PagedResult<WorkflowTaskListItemDto>> GetPendingTasksAsync(Guid userId, int page = 1, int pageSize = 20, WorkflowTaskFilter filter = WorkflowTaskFilter.AllVisible) =>
        repository.GetPendingTasksAsync(userId, page, pageSize, filter);

    public Task<PagedResult<WorkflowTaskListItemDto>> GetCompletedTasksAsync(Guid userId, int page = 1, int pageSize = 20) =>
        repository.GetCompletedTasksAsync(userId, page, pageSize);

    public Task<WorkflowTaskDetailsDto?> GetTaskAsync(Guid taskId, Guid userId) => repository.GetTaskAsync(taskId, userId);
    public Task<PagedResult<WorkflowRequestDto>> GetMyRequestsAsync(Guid userId, int page = 1, int pageSize = 20) => repository.GetMyRequestsAsync(userId, page, pageSize);
    public Task<WorkflowTrackingDto?> GetTrackingAsync(Guid instanceId, Guid userId) => repository.GetTrackingAsync(instanceId, userId);
    public Task<WorkflowRequesterTrackingDto?> GetRequesterTrackingAsync(Guid instanceId, Guid userId) => repository.GetRequesterTrackingAsync(instanceId, userId);
    public Task<WorkflowTrackingDto?> GetAuditAsync(Guid instanceId, Guid staffId) => repository.GetAuditAsync(instanceId, staffId);
    public Task<PagedResult<WorkflowRequestDto>> GetAuditRequestsAsync(Guid definitionId, Guid staffId, int page) => repository.GetAuditRequestsAsync(definitionId, staffId, page);
    public Task<int> GetPendingCountAsync(Guid userId) => repository.GetPendingCountAsync(userId);
    public Task<IReadOnlyList<UserDto>> GetDelegationCandidatesAsync(Guid taskId, Guid userId, string? query) => repository.GetDelegationCandidatesAsync(taskId, userId, query);
}

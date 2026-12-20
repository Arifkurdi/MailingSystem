using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

/// <remarks>Retry a failed command in a fresh service scope.</remarks>
public interface IWorkflowEngine
{
    Task<WorkflowExecutionResult> StartAsync(Guid userId, StartWorkflowDto dto);

    Task<WorkflowExecutionResult> CompleteTaskAsync(Guid taskId, Guid userId, CompleteWorkflowTaskDto dto);

    Task DelegateTaskAsync(Guid taskId, Guid userId, DelegateTaskDto dto);

    Task RevokeDelegationAsync(Guid taskId, Guid userId, RevokeDelegationDto dto);
}

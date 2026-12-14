using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IWorkflowService
{
    Task<Guid> CreateAsync(Guid userId, CreateWorkflowDto dto);

    Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync();

    Task<IReadOnlyList<PublishedWorkflowDto>> GetPublishedAsync();

    Task<WorkflowDefinitionDto?> GetByIdAsync(Guid definitionId);

    Task<WorkflowVersionDto?> GetVersionAsync(Guid versionId);

    Task<Guid> SaveDraftAsync(Guid versionId, SaveWorkflowDraftDto dto);

    Task<Guid> CreateVersionAsync(Guid definitionId, Guid userId);

    Task<WorkflowValidationResult> ValidateAsync(Guid versionId);

    Task<WorkflowValidationResult> PublishAsync(Guid versionId, Guid expectedVersion);

    Task SetActiveAsync(Guid definitionId, bool isActive);
}

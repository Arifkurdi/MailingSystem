using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Interfaces;

public interface IWorkflowRepository
{
    Task<bool> IsActiveUserAsync(Guid userId);
    void Add(WorkflowDefinition definition);
    Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync();
    Task<IReadOnlyList<(PublishedWorkflowDto Template, string BpmnXml)>> GetPublishedAsync();
    Task<WorkflowDefinitionDto?> GetByIdAsync(Guid definitionId);
    Task<WorkflowVersionDto?> GetVersionAsync(Guid versionId);
    Task<WorkflowVersion?> GetDraftAsync(Guid versionId);
    Task<WorkflowDefinition?> GetDefinitionWithVersionsAsync(Guid definitionId);
    void AddVersion(WorkflowVersion version);
    Task<WorkflowVersion?> GetVersionForValidationAsync(Guid versionId);
    Task<bool> HasEligibleAssigneeAsync(AssignmentType type, Guid? userId, Guid? departmentId, Guid? roleId);
    Task<bool> DepartmentExistsAsync(Guid departmentId);
    Task<bool> ActiveRoleExistsAsync(Guid roleId);
    Task<WorkflowVersion?> GetPublishedVersionAsync(Guid definitionId);
    Task<WorkflowDefinition?> GetDefinitionAsync(Guid definitionId);
    Task SaveChangesAsync();
    Task<IDisposable> BeginTransactionAsync();
    Task CommitAsync(IDisposable transaction);
}

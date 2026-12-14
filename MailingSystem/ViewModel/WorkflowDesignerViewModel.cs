using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;

namespace MailingSystem.ViewModel;

public record WorkflowDesignerViewModel(
    Guid DefinitionId, Guid VersionId, string Name, int VersionNumber,
    WorkflowVersionStatus Status)
{
    public bool IsReadOnly => Status != WorkflowVersionStatus.Draft;
}

public record WorkflowIndexViewModel(IReadOnlyList<WorkflowDefinitionDto> Definitions, string? Search);

public class CreateWorkflowViewModel
{
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }
}

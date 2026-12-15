using MailingSystem.Core.Enums;

namespace MailingSystem.Core.Entities;

public class WorkflowVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid WorkflowDefinitionId { get; set; }

    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;

    public int VersionNumber { get; set; } = 1;

    public string BpmnXml { get; set; } = string.Empty;

    public WorkflowVersionStatus Status { get; set; } = WorkflowVersionStatus.Draft;

    public Guid CreatedById { get; set; }

    public User CreatedBy { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PublishedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Guid Version { get; set; } = Guid.NewGuid();
}

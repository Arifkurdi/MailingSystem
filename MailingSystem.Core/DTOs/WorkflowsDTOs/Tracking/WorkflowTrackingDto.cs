using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record WorkflowTrackingDto(
    Guid InstanceId,
    string WorkflowName,
    int VersionNumber,
    string BpmnXml,
    WorkflowInstanceStatus Status,
    string? CurrentNodeId,
    IReadOnlyList<string> VisitedNodeIds,
    IReadOnlyList<string> TraversedFlowIds,
    IReadOnlyList<string> CompletedTaskNodeIds,
    IReadOnlyList<WorkflowHistoryDto> History
)
{
    public Guid DefinitionId { get; init; }
}

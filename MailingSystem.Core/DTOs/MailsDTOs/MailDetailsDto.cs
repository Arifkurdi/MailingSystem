using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record MailDetailsDto(
    Guid Id,
    string Title,
    string Subject,
    string Body,
    Guid SenderId,
    string SenderName,
    MailStatus Status,
    DateTime CreatedAt,
    DateTime? SentAt,
    IReadOnlyList<MailRecipientDto> Recipients
)
{
    public IReadOnlyList<AttachmentDto> Attachments { get; init; } = [];
    public Guid? SelectedWorkflowVersionId { get; init; }
    public WorkflowSummaryDto? Workflow { get; init; }
    public bool IsRead { get; init; } = true;
    public bool IsSenderArchived { get; init; }
    public bool IsRecipientArchived { get; init; }
}

using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IAttachmentService
{
    Task<AttachmentDto> UploadAsync(Guid mailId, Guid userId, string fileName, Stream content,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttachmentDto>> GetByMailAsync(Guid mailId, Guid userId);
    Task<AttachmentDownloadDto> DownloadAsync(Guid attachmentId, Guid userId,
        CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid attachmentId, Guid userId);
}

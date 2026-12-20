namespace MailingSystem.Core.DTOs;

public record AttachmentDownloadDto(Stream Content, string FileName, string ContentType);

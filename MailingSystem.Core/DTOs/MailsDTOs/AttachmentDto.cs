namespace MailingSystem.Core.DTOs;

public record AttachmentDto(Guid Id, string FileName, string ContentType, long SizeInBytes, DateTime UploadedAt);

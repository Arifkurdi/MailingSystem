using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record MailRecipientDto(Guid UserId, string FullName, string Email, RecipientType Type);

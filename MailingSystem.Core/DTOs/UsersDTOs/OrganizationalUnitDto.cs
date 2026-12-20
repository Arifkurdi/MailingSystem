namespace MailingSystem.Core.DTOs;

public record OrganizationalUnitDto(Guid Id, string Name, Guid? ParentId);

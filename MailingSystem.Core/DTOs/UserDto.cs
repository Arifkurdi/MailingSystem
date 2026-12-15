namespace MailingSystem.Core.DTOs;

public record UserDto(
    Guid Id,
    string FullName,
    string Email,
    Guid OrganizationalUnitId,
    string OrganizationalUnitName
);

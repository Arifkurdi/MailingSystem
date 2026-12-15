using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IUserService
{
    Task<bool> IsActiveAsync(Guid id);

    Task<UserDto?> GetByIdAsync(Guid id);

    Task<IReadOnlyList<UserDto>> SearchAsync(string? searchTerm);

    Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId);
}

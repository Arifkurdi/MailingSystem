using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IUserService
{
    Task<bool> IsActiveAsync(Guid id);

    Task<UserDto?> GetByIdAsync(Guid id);

    Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId = null, Guid? roleId = null);

    Task<IReadOnlyList<UserDto>> SearchAsync(
        string? searchTerm,
        Guid? departmentId = null,
        Guid? roleId = null
    );

    Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId);
}

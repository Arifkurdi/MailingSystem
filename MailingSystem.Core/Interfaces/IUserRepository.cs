using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IUserRepository
{
    Task<bool> IsActiveAsync(Guid id);
    Task<UserDto?> GetByIdAsync(Guid id);
    Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId, Guid? roleId);
    Task<IReadOnlyList<UserDto>> SearchAsync(string? searchTerm, Guid? departmentId, Guid? roleId);
    Task<IReadOnlyList<UserDto>> SearchByIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        string? searchTerm
    );
    Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId);
}

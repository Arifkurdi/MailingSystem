using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;

namespace MailingSystem.Infrastructure.Services;

public class UserService(IUserRepository userRepository) : IUserService
{
    public Task<bool> IsActiveAsync(Guid id) => userRepository.IsActiveAsync(id);

    public Task<UserDto?> GetByIdAsync(Guid id) => userRepository.GetByIdAsync(id);

    public Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId = null, Guid? roleId = null) =>
        userRepository.GetActiveByIdAsync(id, departmentId, roleId);

    public Task<IReadOnlyList<UserDto>> SearchAsync(string? searchTerm, Guid? departmentId = null, Guid? roleId = null) =>
        userRepository.SearchAsync(searchTerm, departmentId, roleId);

    public Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId) =>
        userRepository.GetByOrganizationalUnitAsync(unitId);

}

using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IRoleService
{
    Task<IReadOnlyList<RoleDto>> GetAllAsync();

    Task<RoleDto?> GetByIdAsync(Guid roleId);

    Task<IReadOnlyList<RoleDto>> GetByDepartmentAsync(Guid departmentId);
}

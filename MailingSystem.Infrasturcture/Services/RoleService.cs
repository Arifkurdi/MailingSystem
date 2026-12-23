using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class RoleService(AppDbContext context) : IRoleService
{
    public async Task<IReadOnlyList<RoleDto>> GetAllAsync()
    {
        return await context
            .Roles.AsNoTracking()
            .Where(role => role.IsActive)
            .OrderBy(role => role.Name)
            .Select(role => new RoleDto(role.Id, role.Name, role.Code))
            .ToListAsync();
    }

    public Task<RoleDto?> GetByIdAsync(Guid roleId)
    {
        return context
            .Roles.AsNoTracking()
            .Where(role => role.Id == roleId)
            .Select(role => new RoleDto(role.Id, role.Name, role.Code))
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<RoleDto>> GetByDepartmentAsync(Guid departmentId)
    {
        return await context
            .Roles.AsNoTracking()
            .Where(role =>
                role.IsActive
                && role.UserRoles.Any(membership =>
                    membership.User.IsActive && membership.User.OrganizationalUnitId == departmentId
                )
            )
            .OrderBy(role => role.Name)
            .Select(role => new RoleDto(role.Id, role.Name, role.Code))
            .ToListAsync();
    }
}

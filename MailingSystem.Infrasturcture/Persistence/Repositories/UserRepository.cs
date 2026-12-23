using System.Linq.Expressions;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence.Repositories;

public class UserRepository(AppDbContext context) : IUserRepository
{
    private static readonly Expression<Func<User, UserDto>> ToDto = user =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.OrganizationalUnitId,
            user.OrganizationalUnit.Name
        );

    public Task<bool> IsActiveAsync(Guid id) =>
        context.Users.AnyAsync(user => user.Id == id && user.IsActive);

    public Task<UserDto?> GetByIdAsync(Guid id) =>
        context
            .Users.AsNoTracking()
            .Where(user => user.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync();

    public Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId, Guid? roleId) =>
        ActiveUsers(departmentId, roleId)
            .Where(user => user.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync();

    public Task<IReadOnlyList<UserDto>> SearchAsync(
        string? searchTerm,
        Guid? departmentId,
        Guid? roleId
    ) => SearchDirectoryAsync(ActiveUsers(departmentId, roleId), searchTerm);

    public async Task<IReadOnlyList<UserDto>> SearchByIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        string? searchTerm
    )
    {
        var query = context
            .Users.AsNoTracking()
            .Where(user => user.IsActive && userIds.Contains(user.Id));
        return await SearchDirectoryAsync(query, searchTerm);
    }

    public async Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId) =>
        await ActiveUsers(unitId, null).OrderBy(user => user.FullName).Select(ToDto).ToListAsync();

    private static async Task<IReadOnlyList<UserDto>> SearchDirectoryAsync(
        IQueryable<User> query,
        string? searchTerm
    )
    {
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(user => user.FullName.Contains(term) || user.Email.Contains(term));
        }
        return await query
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Take(20)
            .Select(ToDto)
            .ToListAsync();
    }

    private IQueryable<User> ActiveUsers(Guid? departmentId, Guid? roleId)
    {
        var query = context.Users.AsNoTracking().Where(user => user.IsActive);
        if (departmentId is Guid unitId)
            query = query.Where(user => user.OrganizationalUnitId == unitId);
        if (roleId is Guid requiredRoleId)
            query = query.Where(user =>
                user.UserRoles.Any(membership =>
                    membership.RoleId == requiredRoleId && membership.Role.IsActive
                )
            );
        return query;
    }
}

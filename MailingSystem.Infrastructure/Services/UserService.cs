using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace MailingSystem.Infrastructure.Services;

public class UserService : IUserService
{
    private static readonly Expression<Func<User, UserDto>> ToDto = user => new UserDto(
        user.Id,
        user.FullName,
        user.Email,
        user.OrganizationalUnitId,
        user.OrganizationalUnit.Name);

    private readonly AppDbContext _context;

    public UserService(AppDbContext context)
    {
        _context = context;
    }

    public Task<bool> IsActiveAsync(Guid id) =>
        _context.Users.AnyAsync(user => user.Id == id && user.IsActive);

    public async Task<UserDto?> GetByIdAsync(Guid id)
    {
        return await _context
            .Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync();
    }

    public Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId = null, Guid? roleId = null) =>
        ActiveUsers(departmentId, roleId).Where(user => user.Id == id).Select(ToDto).FirstOrDefaultAsync();

    public Task<IReadOnlyList<UserDto>> SearchAsync(
        string? searchTerm, Guid? departmentId = null, Guid? roleId = null) =>
        SearchDirectoryAsync(ActiveUsers(departmentId, roleId), searchTerm);

    internal static async Task<IReadOnlyList<UserDto>> SearchDirectoryAsync(IQueryable<User> query, string? searchTerm)
    {
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();

            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }

        return await query
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .Take(20)
            .Select(ToDto)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId)
    {
        return await ActiveUsers(unitId, null)
            .OrderBy(u => u.FullName)
            .Select(ToDto)
            .ToListAsync();
    }

    private IQueryable<User> ActiveUsers(Guid? departmentId, Guid? roleId)
    {
        var query = _context.Users.AsNoTracking().Where(user => user.IsActive);

        if (departmentId is Guid unitId)
            query = query.Where(user => user.OrganizationalUnitId == unitId);

        if (roleId is Guid requiredRoleId)
            query = query.Where(user => user.UserRoles.Any(membership =>
                membership.RoleId == requiredRoleId && membership.Role.IsActive));

        return query;
    }
}

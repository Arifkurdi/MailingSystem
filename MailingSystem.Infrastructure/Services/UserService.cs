using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class UserService : IUserService
{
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
            .Select(u => new UserDto(
                u.Id,
                u.FullName,
                u.Email,
                u.OrganizationalUnitId,
                u.OrganizationalUnit.Name
            ))
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<UserDto>> SearchAsync(string? searchTerm)
    {
        var query = _context.Users.AsNoTracking().Where(u => u.IsActive);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();

            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }

        return await query
            .OrderBy(u => u.FullName)
            .Take(20)
            .Select(u => new UserDto(
                u.Id,
                u.FullName,
                u.Email,
                u.OrganizationalUnitId,
                u.OrganizationalUnit.Name
            ))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId)
    {
        return await _context
            .Users.AsNoTracking()
            .Where(u => u.OrganizationalUnitId == unitId && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new UserDto(
                u.Id,
                u.FullName,
                u.Email,
                u.OrganizationalUnitId,
                u.OrganizationalUnit.Name
            ))
            .ToListAsync();
    }
}

using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class OrganizationalUnitService : IOrganizationalUnitService
{
    private readonly AppDbContext _context;

    public OrganizationalUnitService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OrganizationalUnitDto>> GetAllAsync()
    {
        return await _context
            .OrganizationalUnits.AsNoTracking()
            .OrderBy(u => u.Name)
            .Select(u => new OrganizationalUnitDto(u.Id, u.Name, u.ParentId))
            .ToListAsync();
    }

    public async Task<OrganizationalUnitDto?> GetByIdAsync(Guid id)
    {
        return await _context
            .OrganizationalUnits.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new OrganizationalUnitDto(u.Id, u.Name, u.ParentId))
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<OrganizationalUnitDto>> GetChildrenAsync(Guid parentId)
    {
        return await _context
            .OrganizationalUnits.AsNoTracking()
            .Where(u => u.ParentId == parentId)
            .OrderBy(u => u.Name)
            .Select(u => new OrganizationalUnitDto(u.Id, u.Name, u.ParentId))
            .ToListAsync();
    }
}

using MailingSystem.Core.DTOs;

namespace MailingSystem.Core.Interfaces;

public interface IOrganizationalUnitService
{
    Task<IReadOnlyList<OrganizationalUnitDto>> GetAllAsync();

    Task<OrganizationalUnitDto?> GetByIdAsync(Guid id);

    Task<IReadOnlyList<OrganizationalUnitDto>> GetChildrenAsync(Guid parentId);
}

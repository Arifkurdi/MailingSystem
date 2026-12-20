using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/organizational-units")]
public class OrganizationalUnitsController(IOrganizationalUnitService units, IRoleService roles) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await units.GetAllAsync());

    [HttpGet("{id:guid}/roles")]
    public async Task<IActionResult> GetRoles(Guid id)
    {
        if (await units.GetByIdAsync(id) is null)
            return NotFound();

        return Ok(await roles.GetByDepartmentAsync(id));
    }
}

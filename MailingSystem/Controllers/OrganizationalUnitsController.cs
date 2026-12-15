using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/organizational-units")]
public class OrganizationalUnitsController(IOrganizationalUnitService units) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await units.GetAllAsync());
}

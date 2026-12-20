using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] string? q, [FromQuery] Guid? departmentId = null, [FromQuery] Guid? roleId = null)
    {
        return Ok(await _userService.SearchAsync(q, departmentId, roleId));
    }
}

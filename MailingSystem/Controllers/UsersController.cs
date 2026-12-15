using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string? q)
    {
        var users = await _userService.SearchAsync(q);
        Console.WriteLine(users);
        return Ok(users);
    }
}

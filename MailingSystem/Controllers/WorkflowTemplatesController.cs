using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/workflow-templates")]
public class WorkflowTemplatesController(
    IWorkflowService workflows, IUserService users, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        if (!await users.IsActiveAsync(currentUser.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        return Ok(await workflows.GetPublishedAsync());
    }
}

using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/workflow-tasks")]
public class WorkflowTasksApiController(
    IWorkflowTaskService tasks, IWorkflowEngine engine, ICurrentUser currentUser
) : ControllerBase
{
    [HttpPost("{id:guid}/complete")]
    public Task<IActionResult> Complete(Guid id, CompleteWorkflowTaskDto dto) => ExecuteAsync(async () =>
        Ok(await engine.CompleteTaskAsync(id, currentUser.UserId, dto)));

    [HttpGet("{id:guid}/delegation-candidates")]
    public Task<IActionResult> GetDelegationCandidates(Guid id, [FromQuery] string? q) => ExecuteAsync(async () =>
        Ok(await tasks.GetDelegationCandidatesAsync(id, currentUser.UserId, q)));

    [HttpPost("{id:guid}/delegate")]
    public Task<IActionResult> Delegate(Guid id, DelegateTaskDto dto) => ExecuteAsync(async () =>
    {
        await engine.DelegateTaskAsync(id, currentUser.UserId, dto);
        return NoContent();
    });

    [HttpPost("{id:guid}/revoke-delegation")]
    public Task<IActionResult> RevokeDelegation(Guid id, RevokeDelegationDto dto) => ExecuteAsync(async () =>
    {
        await engine.RevokeDelegationAsync(id, currentUser.UserId, dto);
        return NoContent();
    });

    [HttpGet("pending-count")]
    public Task<IActionResult> GetPendingCount() => ExecuteAsync(async () =>
        Ok(new { count = await tasks.GetPendingCountAsync(currentUser.UserId) }));

    private async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> operation)
    {
        try
        {
            return await operation();
        }
        catch (ValidationException error)
        {
            return Problem(detail: error.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (UnauthorizedAccessException)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict);
        }
    }
}

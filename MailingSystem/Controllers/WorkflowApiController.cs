using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/workflows")]
[AutoValidateAntiforgeryToken]
public class WorkflowApiController(IWorkflowService workflows, ICurrentUser currentUser)
    : ControllerBase
{
    [HttpGet("versions/{id:guid}")]
    public async Task<IActionResult> GetVersion(Guid id)
    {
        var version = await workflows.GetVersionAsync(id);
        return version is null ? NotFound() : Ok(version);
    }

    [HttpPut("versions/{id:guid}")]
    public Task<IActionResult> SaveDraft(Guid id, SaveWorkflowDraftDto dto) =>
        ExecuteAsync(async () =>
        {
            var version = await workflows.SaveDraftAsync(id, dto);
            return Ok(new { version });
        });

    [HttpPost("versions/{id:guid}/validate")]
    public Task<IActionResult> Validate(Guid id) =>
        ExecuteAsync(async () => Ok(await workflows.ValidateAsync(id)));

    [HttpPost("versions/{id:guid}/publish")]
    public Task<IActionResult> Publish(Guid id, PublishWorkflowRequest request) =>
        ExecuteAsync(async () =>
        {
            var result = await workflows.PublishAsync(id, request.Version);
            return result.IsValid ? NoContent() : BadRequest(result);
        });

    [HttpPost("{id:guid}/versions")]
    public Task<IActionResult> CreateVersion(Guid id) =>
        ExecuteAsync(async () =>
        {
            try
            {
                var versionId = await workflows.CreateVersionAsync(id, currentUser.UserId);
                return CreatedAtAction(
                    nameof(GetVersion),
                    new { id = versionId },
                    new
                    {
                        id = versionId,
                        designerUrl = Url.Action(
                            nameof(WorkflowController.Designer),
                            "Workflow",
                            new { id = versionId }
                        ),
                    }
                );
            }
            catch (DbUpdateException error) when (SqliteWriteConflict.IsCompetingDraftInsert(error))
            {
                return Problem(
                    detail: "Another request created a workflow version. Reload before retrying.",
                    statusCode: StatusCodes.Status409Conflict
                );
            }
        });

    [HttpPatch("{id:guid}/active")]
    public Task<IActionResult> SetActive(Guid id, [FromBody] bool isActive) =>
        ExecuteAsync(async () =>
        {
            await workflows.SetActiveAsync(id, isActive);
            return NoContent();
        });

    [HttpGet("assignees/{id:guid}")]
    public async Task<IActionResult> GetAssignee(
        Guid id,
        [FromServices] IUserService users,
        [FromQuery] Guid? departmentId,
        [FromQuery] Guid? roleId
    )
    {
        var user = await users.GetActiveByIdAsync(id, departmentId, roleId);
        return user is null ? NotFound() : Ok(user);
    }

    private async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> operation)
    {
        try
        {
            return await operation();
        }
        catch (KeyNotFoundException error)
        {
            return Problem(detail: error.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (ValidationException error)
        {
            return Problem(detail: error.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (DbUpdateConcurrencyException error)
        {
            return Problem(detail: error.Message, statusCode: StatusCodes.Status409Conflict);
        }
        catch (UnauthorizedAccessException)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden);
        }
    }
}

public record PublishWorkflowRequest(Guid Version);

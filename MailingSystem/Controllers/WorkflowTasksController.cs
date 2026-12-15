using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Interfaces;
using MailingSystem.ViewModel;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[DevelopmentWorkflow]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("WorkflowTasks")]
public class WorkflowTasksController(IWorkflowTaskService tasks, ICurrentUser currentUser) : Controller
{
    [HttpGet("")]
    public Task<IActionResult> Index(bool completed = false, int page = 1) => ReadAsync(async () =>
    {
        var result = completed
            ? await tasks.GetCompletedTasksAsync(currentUser.UserId, page)
            : await tasks.GetPendingTasksAsync(currentUser.UserId, page);
        return View(new WorkflowTaskPageViewModel(result, completed));
    });

    [HttpGet("Details/{id:guid}")]
    public Task<IActionResult> Details(Guid id) => ReadAsync(async () =>
    {
        var task = await tasks.GetTaskAsync(id, currentUser.UserId);
        return task is null ? NotFound() : View(task);
    });

    [HttpGet("MyRequests")]
    public Task<IActionResult> MyRequests(int page = 1) => ReadAsync(async () =>
        View(await tasks.GetMyRequestsAsync(currentUser.UserId, page)));

    [HttpGet("Tracking/{id:guid}")]
    public Task<IActionResult> Tracking(Guid id) => ReadAsync(async () =>
    {
        var tracking = await tasks.GetRequesterTrackingAsync(id, currentUser.UserId);
        return tracking is null ? NotFound() : View(tracking);
    });

    [HttpGet("Audit/Definitions/{id:guid}")]
    public Task<IActionResult> AuditIndex(Guid id, int page, [FromServices] IConfiguration configuration,
        [FromServices] IWorkflowService workflows) => ReadAsync(async () =>
    {
        if (!WorkflowAuditAccess.IsAllowed(configuration, currentUser.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        var requests = await tasks.GetAuditRequestsAsync(id, currentUser.UserId, page);
        var definition = await workflows.GetByIdAsync(id);
        return definition is null ? NotFound() :
            View(new WorkflowAuditPageViewModel(id, definition.Name, requests));
    });

    [HttpGet("Audit/Instances/{id:guid}")]
    public Task<IActionResult> Audit(Guid id, [FromServices] IConfiguration configuration) => ReadAsync(async () =>
    {
        if (!WorkflowAuditAccess.IsAllowed(configuration, currentUser.UserId))
            return StatusCode(StatusCodes.Status403Forbidden);

        var tracking = await tasks.GetAuditAsync(id, currentUser.UserId);
        return tracking is null ? NotFound() : View(tracking);
    });

    private async Task<IActionResult> ReadAsync(Func<Task<IActionResult>> read)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        try
        {
            return await read();
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (ValidationException)
        {
            return BadRequest();
        }
    }
}

public static class WorkflowAuditAccess
{
    public static bool IsAllowed(IConfiguration configuration, Guid userId) =>
        userId != Guid.Empty && configuration.GetSection("WorkflowAudit:StaffIds").GetChildren()
            .Any(entry => Guid.TryParse(entry.Value, out var allowed) && allowed == userId);
}

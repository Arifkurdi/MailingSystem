using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Controllers;

[ApiController]
[Route("api/notifications")]
[DevelopmentWorkflow]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController(INotificationService service, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> Get(bool unreadOnly = false, int page = 1, int pageSize = 20) =>
        ExecuteAsync(async () => Ok(await service.GetAsync(currentUser.UserId, unreadOnly, page, pageSize)));

    [HttpGet("unread-count")]
    public Task<IActionResult> GetUnreadCount() => ExecuteAsync(async () =>
        Ok(new { count = await service.GetUnreadCountAsync(currentUser.UserId) }));

    [HttpPatch("{id:guid}/read")]
    public Task<IActionResult> MarkAsRead(Guid id) => ExecuteAsync(async () =>
    {
        await service.MarkAsReadAsync(id, currentUser.UserId);
        return NoContent();
    });

    [HttpPatch("read-all")]
    public Task<IActionResult> MarkAllAsRead() => ExecuteAsync(async () =>
    {
        await service.MarkAllAsReadAsync(currentUser.UserId);
        return NoContent();
    });

    private async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> action)
    {
        if (ProfileChanged())
            return Conflict();

        try
        {
            return await action();
        }
        catch (UnauthorizedAccessException)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound);
        }
        catch (ValidationException error)
        {
            return Problem(detail: error.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private bool ProfileChanged() =>
        Request.Headers.TryGetValue("X-Notification-Profile", out var profile)
        && (!Guid.TryParse(profile.ToString(), out var id) || id != currentUser.UserId);
}

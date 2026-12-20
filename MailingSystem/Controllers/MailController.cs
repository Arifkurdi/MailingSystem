using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Controllers;

[ApiController]
[DevelopmentWorkflow]
[Route("api/mails")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MailController : ControllerBase
{
    private readonly IMailService _mailService;
    private readonly ICurrentUser _currentUser;

    public MailController(IMailService mailService, ICurrentUser currentUser)
    {
        _mailService = mailService;
        _currentUser = currentUser;
    }

    [HttpPost("drafts")]
    public Task<IActionResult> CreateDraft(ComposeMailDto dto) => ExecuteWriteAsync(async () =>
    {
        var id = await _mailService.CreateDraftAsync(_currentUser.UserId, dto);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    });

    [HttpPut("drafts/{id:guid}")]
    public Task<IActionResult> UpdateDraft(Guid id, ComposeMailDto dto) => ExecuteWriteAsync(async () =>
    {
        await _mailService.UpdateDraftAsync(id, _currentUser.UserId, dto);

        return NoContent();
    });

    [HttpPost("send")]
    public Task<IActionResult> Send(ComposeMailDto dto) => ExecuteWriteAsync(async () =>
    {
        var id = await _mailService.SendAsync(_currentUser.UserId, dto);

        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    });

    [HttpPost("drafts/{id:guid}/send")]
    public Task<IActionResult> SendDraft(Guid id, ComposeMailDto dto) => ExecuteWriteAsync(async () =>
    {
        await _mailService.SendDraftAsync(id, _currentUser.UserId, dto);

        return NoContent();
    });

    [HttpDelete("drafts/{id:guid}")]
    public Task<IActionResult> DeleteDraft(Guid id) => ExecuteWriteAsync(async () =>
    {
        await _mailService.DeleteDraftAsync(id, _currentUser.UserId);

        return NoContent();
    });

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        try
        {
            var mail = await _mailService.GetByIdAsync(id, _currentUser.UserId);
            return mail is null ? NotFound() : Ok(mail);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
    }

    private async Task<IActionResult> ExecuteWriteAsync(Func<Task<IActionResult>> write)
    {
        try
        {
            return await write();
        }
        catch (ValidationException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status400BadRequest);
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

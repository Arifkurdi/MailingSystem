using System.Diagnostics;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Models;
using MailingSystem.ViewModel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Controllers;

[AutoValidateAntiforgeryToken]
[DevelopmentWorkflow]
public class DetailsController(IMailService mailService, ICurrentUser currentUser) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        Guid id, int page = 1, string? folder = null, string? search = null, bool unreadOnly = false)
    {
        MailDetailsDto? mail;
        try
        {
            mail = await mailService.GetByIdAsync(id, currentUser.UserId);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        if (mail is null)
            return NotFound();

        page = Math.Max(1, page);
        if (mail.Status == MailStatus.Draft)
            return RedirectToAction(nameof(HomeController.ComposeDraft), "Home", new { id, page, search });

        return View(new MailViewModel
        {
            Mail = mail,
            FolderPage = page,
            FolderName = GetFolderName(folder),
            Search = search,
            UnreadOnly = unreadOnly,
            IsSender = mail.SenderId == currentUser.UserId,
            IsRecipient = mail.Recipients.Any(recipient => recipient.UserId == currentUser.UserId),
        });
    }

    [HttpPost]
    public Task<IActionResult> SetRead(
        Guid id, bool? isRead, int page = 1, string? folder = null, string? search = null,
        bool unreadOnly = false)
    {
        if (isRead is null || !ModelState.IsValid)
            return Task.FromResult<IActionResult>(BadRequest());

        return UpdateMailboxAsync(async () =>
        {
            await mailService.SetReadStatusAsync(id, currentUser.UserId, isRead.Value);
            return RedirectToAction(nameof(Index), new { id, page, folder = GetFolderName(folder), search, unreadOnly });
        });
    }

    [HttpPost]
    public Task<IActionResult> SetArchived(
        Guid id, MailboxSide? side, bool? isArchived, int page = 1, string? folder = null,
        string? search = null, bool unreadOnly = false)
    {
        if (side is null || !Enum.IsDefined(side.Value) || isArchived is null || !ModelState.IsValid)
            return Task.FromResult<IActionResult>(BadRequest());

        return UpdateMailboxAsync(async () =>
        {
            if (isArchived.Value)
                await mailService.ArchiveAsync(id, currentUser.UserId, side.Value);
            else
                await mailService.RestoreAsync(id, currentUser.UserId, side.Value);

            return RedirectToAction(GetFolderName(folder), "Home", new { page, search, unreadOnly });
        });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(
        new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier }
    );

    private static string GetFolderName(string? folder) => folder switch
    {
        nameof(MailFolder.Sent) or nameof(MailFolder.Archive) or nameof(MailFolder.Drafts) => folder,
        _ => nameof(MailFolder.Inbox),
    };

    private async Task<IActionResult> UpdateMailboxAsync(Func<Task<IActionResult>> update)
    {
        try
        {
            return await update();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict();
        }
    }
}

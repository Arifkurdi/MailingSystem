using System.Diagnostics;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Models;
using Microsoft.AspNetCore.Mvc;
using ViewModel;

namespace MailingSystem.Controllers;

[DevelopmentWorkflow]
public class HomeController(IMailService mailService, ICurrentUser currentUser, IUserService userService)
    : Controller
{
    [HttpGet]
    public Task<IActionResult> Inbox(int page = 1, string? search = null, bool unreadOnly = false) =>
        ShowMailboxAsync(MailFolder.Inbox, page, search, unreadOnly);

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(
            new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier }
        );
    }

    [HttpGet]
    public Task<IActionResult> Sent(int page = 1, string? search = null) =>
        ShowMailboxAsync(MailFolder.Sent, page, search);

    [HttpGet]
    public Task<IActionResult> Archive(int page = 1, string? search = null, bool unreadOnly = false) =>
        ShowMailboxAsync(MailFolder.Archive, page, search, unreadOnly);

    [HttpGet]
    public Task<IActionResult> Drafts(int page = 1, string? search = null) =>
        ShowMailboxAsync(MailFolder.Drafts, page, search);

    private async Task<IActionResult> ShowMailboxAsync(
        MailFolder folder, int page, string? search, bool unreadOnly = false)
    {
        var query = new MailboxQueryDto
        {
            Folder = folder,
            Search = search?.Trim(),
            Page = Math.Max(1, page),
            PageSize = 15,
            UnreadOnly = unreadOnly,
        };
        var mails = await mailService.GetMailboxAsync(currentUser.UserId, query);

        return View(nameof(Inbox), new HomeViewModel
        {
            Folder = folder,
            Mails = mails,
            Search = query.Search,
            UnreadOnly = unreadOnly,
        });
    }

    [HttpGet]
    public async Task<IActionResult> Compose(Guid id = default)
    {
        if (id == Guid.Empty)
            return View(new ComposeViewModel());

        MailDetailsDto? mail;
        try
        {
            mail = await mailService.GetByIdAsync(id, currentUser.UserId);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (mail is null || (mail.Workflow is not null && mail.SenderId != currentUser.UserId &&
            !mail.Recipients.Any(recipient => recipient.UserId == currentUser.UserId)))
            return NotFound();
        if (mail.Status == MailStatus.Draft)
            return RedirectToAction(nameof(ComposeDraft), new { id });

        var replyRecipient = await userService.GetByIdAsync(mail.SenderId);

        var model = new ComposeViewModel
        {
            ReplyToId = mail.Id,
            ReplyToTitle = mail.Subject,
            ReplyToAddress = replyRecipient?.Email ?? mail.SenderName,
            ReplyRecipient = replyRecipient,
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ComposeDraft(Guid id, int page = 1, string? search = null)
    {
        MailDetailsDto? draft;
        try
        {
            draft = await mailService.GetByIdAsync(id, currentUser.UserId);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
        if (draft?.Status != MailStatus.Draft)
            return NotFound();

        return View(nameof(Compose), new ComposeViewModel
        {
            Draft = draft,
            DraftFolderPage = Math.Max(1, page),
            DraftFolderSearch = search,
        });
    }
}

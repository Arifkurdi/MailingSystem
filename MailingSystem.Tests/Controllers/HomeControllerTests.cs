using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using Microsoft.AspNetCore.Mvc;
using ViewModel;

namespace MailingSystem.Tests.Controllers;

public class HomeControllerTests
{
    private readonly StubCurrentUser _currentUser = new();

    [Theory]
    [InlineData("Inbox", 1)]
    [InlineData("Inbox", 3)]
    [InlineData("Sent", 1)]
    [InlineData("Sent", 3)]
    [InlineData("Archive", 1)]
    [InlineData("Archive", 3)]
    [InlineData("Drafts", 1)]
    [InlineData("Drafts", 3)]
    public async Task Folder_ReturnsItsOwnServiceResultAndFolderName(
        string folder,
        int requestedPage
    )
    {
        var page = new PagedResult<MailListItemDto>([], 60, requestedPage, 15);
        var service = new StubMailService { PageResult = page };
        var controller = new HomeController(service, _currentUser, new StubUserDirectory());

        var result = folder switch
        {
            "Inbox" => await controller.Inbox(requestedPage),
            "Sent" => await controller.Sent(requestedPage),
            "Archive" => await controller.Archive(requestedPage),
            "Drafts" => await controller.Drafts(requestedPage),
            _ => throw new ArgumentOutOfRangeException(nameof(folder)),
        };

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<HomeViewModel>(view.Model);
        var query = Assert.IsType<MailboxQueryDto>(service.RequestedMailbox);
        Assert.Equal(_currentUser.UserId, service.RequestedUserId);
        Assert.Equal(folder, query.Folder.ToString());
        Assert.Equal(folder, model.FolderName);
        Assert.Same(page, model.Mails);
        Assert.Equal(requestedPage, query.Page);
        Assert.Equal(15, query.PageSize);
        Assert.Equal("Inbox", view.ViewName);
    }

    [Theory]
    [InlineData("Sent")]
    [InlineData("Archive")]
    [InlineData("Drafts")]
    public async Task Folder_WhenPageIsOmitted_RequestsFirstPage(string folder)
    {
        var service = new StubMailService();
        var controller = new HomeController(service, _currentUser, new StubUserDirectory());

        _ = folder switch
        {
            "Sent" => await controller.Sent(),
            "Archive" => await controller.Archive(),
            "Drafts" => await controller.Drafts(),
            _ => throw new ArgumentOutOfRangeException(nameof(folder)),
        };

        var query = Assert.IsType<MailboxQueryDto>(service.RequestedMailbox);
        Assert.Equal(folder, query.Folder.ToString());
        Assert.Equal(1, query.Page);
        Assert.Equal(15, query.PageSize);
    }

    [Fact]
    public async Task Inbox_WhenPageIsOmitted_RequestsFirstPage()
    {
        var service = new StubMailService();
        var controller = new HomeController(service, _currentUser, new StubUserDirectory());

        await controller.Inbox();

        var query = Assert.IsType<MailboxQueryDto>(service.RequestedMailbox);
        Assert.Equal(MailFolder.Inbox, query.Folder);
        Assert.Equal(1, query.Page);
        Assert.Equal(15, query.PageSize);
    }

    [Fact]
    public async Task Inbox_WhenPageIsSpecified_ReturnsTheRequestedPageInTheViewModel()
    {
        var page = new PagedResult<MailListItemDto>([], 60, 3, 15);
        var service = new StubMailService { PageResult = page };
        var controller = new HomeController(service, _currentUser, new StubUserDirectory());

        var result = await controller.Inbox(3);

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<HomeViewModel>(view.Model);
        Assert.Same(page, model.Mails);
        var query = Assert.IsType<MailboxQueryDto>(service.RequestedMailbox);
        Assert.Equal(3, query.Page);
        Assert.Equal(15, query.PageSize);
    }

    [Fact]
    public async Task Inbox_WhenInboxIsEmpty_ReturnsAnEmptyPage()
    {
        var controller = new HomeController(new StubMailService(), _currentUser, new StubUserDirectory());

        var result = await controller.Inbox();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<HomeViewModel>(view.Model);
        Assert.Empty(model.Mails.Items);
        Assert.Equal(0, model.Mails.TotalCount);
    }

    [Fact]
    public async Task Compose_WhenReplying_ProvidesOriginalSubjectAndSender()
    {
        var sender = new UserDto(Guid.NewGuid(), "Sender", "sender@example.com", Guid.NewGuid(), "Office");
        var mail = new MailDetailsDto(Guid.NewGuid(), "", "Project update", "Original message\nSecond line",
            sender.Id, sender.FullName, MailStatus.Sent, DateTime.UtcNow, DateTime.UtcNow, []);
        var service = new StubMailService { MailResult = mail };
        var controller = new HomeController(service, _currentUser, new StubUserDirectory(sender));

        var view = Assert.IsType<ViewResult>(await controller.Compose(mail.Id));
        var model = Assert.IsType<ComposeViewModel>(view.Model);

        Assert.Equal(mail.Id, service.RequestedId);
        Assert.Equal(mail.Id, model.ReplyToId);
        Assert.Equal(_currentUser.UserId, service.RequestedUserId);
        Assert.Equal(sender.Email, model.ReplyToAddress);
        Assert.Same(sender, model.ReplyRecipient);
        Assert.Equal(mail.Subject, model.ReplyToTitle);
    }

    [Fact]
    public async Task Compose_WhenViewerOnlyHasWorkflowAccess_DoesNotOpenReplyForm()
    {
        var mail = new MailDetailsDto(Guid.NewGuid(), "", "Request", "Review this request",
            Guid.NewGuid(), "Sender", MailStatus.Sent, DateTime.UtcNow, DateTime.UtcNow, [])
        {
            Workflow = new(Guid.NewGuid(), "Resignation", 1, WorkflowInstanceStatus.Waiting,
                "HR Approval", DateTime.UtcNow, null),
        };
        var controller = new HomeController(new StubMailService { MailResult = mail }, _currentUser, new StubUserDirectory());

        Assert.IsType<NotFoundResult>(await controller.Compose(mail.Id));
    }
}

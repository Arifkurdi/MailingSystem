using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.ViewModel;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Tests.Controllers;

public class DetailsControllerTests
{
    private readonly StubCurrentUser _currentUser = new();

    [Theory]
    [InlineData("Inbox")]
    [InlineData("Sent")]
    [InlineData("Archive")]
    [InlineData("Drafts")]
    public async Task Index_PreservesOriginatingFolderPageAndFilters(string folder)
    {
        var mail = CreateMail();
        var controller = new DetailsController(new StubMailService { MailResult = mail }, _currentUser);

        var result = await controller.Index(mail.Id, 3, folder, "Test", true);

        var model = Assert.IsType<MailViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(folder, model.FolderName);
        Assert.Equal(3, model.FolderPage);
        Assert.Equal("Test", model.Search);
        Assert.True(model.UnreadOnly);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Error")]
    public async Task Index_UnsupportedFolder_FallsBackToInbox(string? folder)
    {
        var mail = CreateMail();
        var controller = new DetailsController(new StubMailService { MailResult = mail }, _currentUser);

        var result = await controller.Index(mail.Id, 2, folder);

        var model = Assert.IsType<MailViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal("Inbox", model.FolderName);
        Assert.Equal(2, model.FolderPage);
    }

    private static MailDetailsDto CreateMail() => new(
        Guid.NewGuid(), "", "Test message", "Test body", Guid.NewGuid(), "Sender",
        MailStatus.Sent, DateTime.UtcNow, DateTime.UtcNow, []);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    [InlineData(0, 1)]
    [InlineData(-2, 1)]
    public async Task Index_WhenMailExists_ReturnsMailAndValidFolderPage(
        int page,
        int expectedFolderPage
    )
    {
        var mail = CreateMail();
        var service = new StubMailService { MailResult = mail };
        var controller = new DetailsController(service, _currentUser);

        var result = await controller.Index(mail.Id, page);

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<MailViewModel>(view.Model);
        Assert.Same(mail, model.Mail);
        Assert.Equal(expectedFolderPage, model.FolderPage);
        Assert.Equal(mail.Id, service.RequestedId);
        Assert.Equal(_currentUser.UserId, service.RequestedUserId);
    }

    [Fact]
    public async Task Index_WhenPageIsOmitted_DefaultsToFirstFolderPage()
    {
        var mail = CreateMail();
        var controller = new DetailsController(new StubMailService { MailResult = mail }, _currentUser);

        var result = await controller.Index(mail.Id);

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<MailViewModel>(view.Model);
        Assert.Equal(1, model.FolderPage);
        Assert.Equal("Inbox", model.FolderName);
    }

    [Fact]
    public async Task Index_WhenMailDoesNotExist_ReturnsNotFound()
    {
        var service = new StubMailService();
        var controller = new DetailsController(service, _currentUser);
        var id = CreateMail().Id;

        var result = await controller.Index(id, 4);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(id, service.RequestedId);
    }
}

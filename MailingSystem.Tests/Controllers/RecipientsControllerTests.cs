using MailingSystem.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Tests.Controllers;

public class RecipientsControllerTests
{
    [Theory]
    [InlineData("ALI", "1")]
    [InlineData("AMJED@", "4")]
    public void Search_MatchesNameOrEmailCaseInsensitively(string query, string expectedId)
    {
        var response = Assert.IsType<OkObjectResult>(new RecipientsController().Search(query));
        var recipient = Assert.Single(Assert.IsAssignableFrom<IEnumerable<RecipientDto>>(response.Value));
        Assert.Equal(expectedId, recipient.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("unmatched")]
    public void Search_WhenQueryIsBlankOrUnmatched_ReturnsAnEmptyList(string? query)
    {
        var response = Assert.IsType<OkObjectResult>(new RecipientsController().Search(query));
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<RecipientDto>>(response.Value));
    }
}

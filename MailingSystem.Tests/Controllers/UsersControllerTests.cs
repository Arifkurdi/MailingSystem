using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.Tests.Controllers;

public class UsersControllerTests
{
    [Theory]
    [InlineData("  أحمد  ")]
    [InlineData(null)]
    public async Task Search_ForwardsQueryAndReturnsServiceResults(string? query)
    {
        var user = new UserDto(Guid.NewGuid(), "أحمد", "ahmed@example.test", Guid.NewGuid(), "Records");
        var service = new SearchUserService([user]);

        var result = await new UsersController(service).Search(query);

        Assert.Equal(query, Assert.Single(service.SearchTerms));
        var response = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(user, Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<UserDto>>(response.Value)));
    }

    [Fact]
    public async Task Search_WhenNoUsersMatch_ReturnsOkWithAnEmptyList()
    {
        var service = new SearchUserService([]);
        var result = await new UsersController(service).Search("unknown");

        var response = Assert.IsType<OkObjectResult>(result);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<UserDto>>(response.Value));
    }

    private sealed class SearchUserService(IReadOnlyList<UserDto> results) : IUserService
    {
        public List<string?> SearchTerms { get; } = [];

        public Task<IReadOnlyList<UserDto>> SearchAsync(string? searchTerm)
        {
            SearchTerms.Add(searchTerm);
            return Task.FromResult(results);
        }

        public Task<bool> IsActiveAsync(Guid id) => throw new NotSupportedException();
        public Task<UserDto?> GetByIdAsync(Guid id) => throw new NotSupportedException();
        public Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId) => throw new NotSupportedException();
    }
}

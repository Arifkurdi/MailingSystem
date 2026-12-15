using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public class DirectoryServiceTests : IAsyncLifetime
{
    private readonly AppDbContext _context = new(
        new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=:memory:").Options);

    public async Task InitializeAsync()
    {
        await _context.Database.OpenConnectionAsync();
        await _context.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync() => _context.DisposeAsync().AsTask();

    [Fact]
    public async Task UserSearch_TrimsTerm_MatchesNameAndEmail_AndExcludesInactiveUsers()
    {
        var unit = new OrganizationalUnit { Name = "Records" };
        var nameMatch = new User { FullName = "Amina أحمد", Email = "amina@example.test", OrganizationalUnit = unit };
        var emailMatch = new User { FullName = "Maha", Email = "أحمد@example.test", OrganizationalUnit = unit };
        var inactive = new User { FullName = "Inactive أحمد", Email = "inactive@example.test", OrganizationalUnit = unit, IsActive = false };
        var unrelated = new User { FullName = "Other", Email = "other@example.test", OrganizationalUnit = unit };
        _context.Users.AddRange(emailMatch, inactive, unrelated, nameMatch);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var service = new UserService(_context);
        var results = await service.SearchAsync("  أحمد  ");

        Assert.Equal(
            new[]
            {
                new UserDto(nameMatch.Id, nameMatch.FullName, nameMatch.Email, unit.Id, unit.Name),
                new UserDto(emailMatch.Id, emailMatch.FullName, emailMatch.Email, unit.Id, unit.Name)
            },
            results);
        Assert.Empty(await service.SearchAsync("unmatched"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task UserSearch_WithoutTerm_ReturnsFirstTwentyInNameOrder(string? query)
    {
        var unit = new OrganizationalUnit { Name = "Records" };
        _context.Users.AddRange(Enumerable.Range(0, 23).Reverse().Select(index => new User
        {
            FullName = $"User {index:D2}",
            Email = $"user{index}@example.test",
            OrganizationalUnit = unit
        }));
        await _context.SaveChangesAsync();

        var results = await new UserService(_context).SearchAsync(query);

        Assert.Equal(Enumerable.Range(0, 20).Select(index => $"User {index:D2}"), results.Select(user => user.FullName));
    }

    [Fact]
    public async Task UserLookups_ProjectTheDepartmentAndFilterDepartmentListings()
    {
        var archive = new OrganizationalUnit { Name = "Archive" };
        var records = new OrganizationalUnit { Name = "Records" };
        var first = new User { FullName = "Amina", Email = "amina@example.test", OrganizationalUnit = archive };
        var last = new User { FullName = "Zain", Email = "zain@example.test", OrganizationalUnit = archive };
        var inactive = new User { FullName = "Inactive", Email = "inactive@example.test", OrganizationalUnit = archive, IsActive = false };
        var elsewhere = new User { FullName = "Maha", Email = "maha@example.test", OrganizationalUnit = records };
        _context.Users.AddRange(last, inactive, elsewhere, first);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var service = new UserService(_context);
        Assert.Equal(new UserDto(first.Id, first.FullName, first.Email, archive.Id, archive.Name), await service.GetByIdAsync(first.Id));
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
        Assert.Equal(new[] { first.Id, last.Id }, (await service.GetByOrganizationalUnitAsync(archive.Id)).Select(user => user.Id));
        Assert.Empty(await service.GetByOrganizationalUnitAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task OrganizationLookups_ReturnNameOrder_AndOnlyDirectChildren()
    {
        var root = new OrganizationalUnit { Name = "Head Office" };
        var records = new OrganizationalUnit { Name = "Records", Parent = root };
        var archive = new OrganizationalUnit { Name = "Archive", Parent = root };
        var branch = new OrganizationalUnit { Name = "Branch", Parent = archive };
        _context.OrganizationalUnits.AddRange(records, archive, branch);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var service = new OrganizationalUnitService(_context);
        Assert.Equal(new[] { "Archive", "Branch", "Head Office", "Records" }, (await service.GetAllAsync()).Select(unit => unit.Name));
        Assert.Equal(new[] { archive.Id, records.Id }, (await service.GetChildrenAsync(root.Id)).Select(unit => unit.Id));
        Assert.Equal(new OrganizationalUnitDto(branch.Id, branch.Name, archive.Id), await service.GetByIdAsync(branch.Id));
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
        Assert.Empty(await service.GetChildrenAsync(branch.Id));
    }
}

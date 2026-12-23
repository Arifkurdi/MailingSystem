using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public class DirectoryServiceTests : IAsyncLifetime
{
    private readonly AppDbContext _context = new(
        new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=:memory:").Options
    );

    public async Task InitializeAsync()
    {
        await _context.Database.OpenConnectionAsync();
        await _context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _context.DisposeAsync().AsTask();

    [Fact]
    public async Task UserSearch_TrimsTerm_MatchesNameAndEmail_AndExcludesInactiveUsers()
    {
        var unit = new OrganizationalUnit { Name = "Records" };
        var nameMatch = new User
        {
            FullName = "Amina أحمد",
            Email = "amina@example.test",
            OrganizationalUnit = unit,
        };
        var emailMatch = new User
        {
            FullName = "Maha",
            Email = "أحمد@example.test",
            OrganizationalUnit = unit,
        };
        var inactive = new User
        {
            FullName = "Inactive أحمد",
            Email = "inactive@example.test",
            OrganizationalUnit = unit,
            IsActive = false,
        };
        var unrelated = new User
        {
            FullName = "Other",
            Email = "other@example.test",
            OrganizationalUnit = unit,
        };
        _context.Users.AddRange(emailMatch, inactive, unrelated, nameMatch);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var service = new UserService(new UserRepository(_context));
        var results = await service.SearchAsync("  أحمد  ");

        Assert.Equal(
            new[]
            {
                new UserDto(nameMatch.Id, nameMatch.FullName, nameMatch.Email, unit.Id, unit.Name),
                new UserDto(
                    emailMatch.Id,
                    emailMatch.FullName,
                    emailMatch.Email,
                    unit.Id,
                    unit.Name
                ),
            },
            results
        );
        Assert.Empty(await service.SearchAsync("unmatched"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task UserSearch_WithoutTerm_ReturnsFirstTwentyInNameOrder(string? query)
    {
        var unit = new OrganizationalUnit { Name = "Records" };
        var employees = Enumerable
            .Range(0, 23)
            .Reverse()
            .Select(index => new User
            {
                FullName = $"User {index:D2}",
                Email = $"user{index}@example.test",
                OrganizationalUnit = unit,
            })
            .ToArray();
        _context.Users.AddRange(employees);
        await _context.SaveChangesAsync();

        var results = await new UserService(new UserRepository(_context)).SearchAsync(query);

        Assert.Equal(
            Enumerable.Range(0, 20).Select(index => $"User {index:D2}"),
            results.Select(user => user.FullName)
        );
        Assert.Equal(
            employees[0].Id,
            (await new UserService(new UserRepository(_context)).GetActiveByIdAsync(employees[0].Id, unit.Id))?.Id
        );
    }

    [Fact]
    public async Task UserLookups_ProjectTheDepartmentAndFilterDepartmentListings()
    {
        var archive = new OrganizationalUnit { Name = "Archive" };
        var records = new OrganizationalUnit { Name = "Records" };
        var first = new User
        {
            FullName = "Amina",
            Email = "amina@example.test",
            OrganizationalUnit = archive,
        };
        var last = new User
        {
            FullName = "Zain",
            Email = "zain@example.test",
            OrganizationalUnit = archive,
        };
        var inactive = new User
        {
            FullName = "Inactive",
            Email = "inactive@example.test",
            OrganizationalUnit = archive,
            IsActive = false,
        };
        var elsewhere = new User
        {
            FullName = "Maha",
            Email = "maha@example.test",
            OrganizationalUnit = records,
        };
        _context.Users.AddRange(last, inactive, elsewhere, first);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var service = new UserService(new UserRepository(_context));
        Assert.Equal(
            new UserDto(first.Id, first.FullName, first.Email, archive.Id, archive.Name),
            await service.GetByIdAsync(first.Id)
        );
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
        Assert.Equal(
            new[] { first.Id, last.Id },
            (await service.GetByOrganizationalUnitAsync(archive.Id)).Select(user => user.Id)
        );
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
        Assert.Equal(
            new[] { "Archive", "Branch", "Head Office", "Records" },
            (await service.GetAllAsync()).Select(unit => unit.Name)
        );
        Assert.Equal(
            new[] { archive.Id, records.Id },
            (await service.GetChildrenAsync(root.Id)).Select(unit => unit.Id)
        );
        Assert.Equal(
            new OrganizationalUnitDto(branch.Id, branch.Name, archive.Id),
            await service.GetByIdAsync(branch.Id)
        );
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
        Assert.Empty(await service.GetChildrenAsync(branch.Id));
    }

    [Fact]
    public async Task RoleDirectory_ReturnsDistinctActiveRolesHeldByActiveDirectMembers()
    {
        var finance = new OrganizationalUnit { Name = "Finance" };
        var it = new OrganizationalUnit { Name = "IT" };
        var financeBranch = new OrganizationalUnit { Name = "Branch", Parent = finance };
        var accountant = new Role { Name = "Accountant", Code = "ACCOUNTANT" };
        var manager = new Role { Name = "Department Manager", Code = "MANAGER" };
        var auditor = new Role { Name = "Auditor", Code = "AUDITOR" };
        var engineer = new Role { Name = "Engineer", Code = "ENGINEER" };
        var inactiveRole = new Role
        {
            Name = "Inactive role",
            Code = "INACTIVE",
            IsActive = false,
        };
        var ahmed = AddEmployee("Ahmed", finance, manager, accountant, inactiveRole);
        AddEmployee("Mohamed", finance, accountant);
        AddEmployee("Inactive", finance, auditor).IsActive = false;
        AddEmployee("Branch engineer", financeBranch, engineer);
        _context.OrganizationalUnits.Add(it);
        await _context.SaveChangesAsync();

        var service = new RoleService(_context);
        Assert.Equal(
            new[] { accountant.Id, auditor.Id, manager.Id, engineer.Id },
            (await service.GetAllAsync()).Select(role => role.Id)
        );
        Assert.Equal(
            new[] { accountant.Id, manager.Id },
            (await service.GetByDepartmentAsync(finance.Id)).Select(role => role.Id)
        );
        Assert.Empty(await service.GetByDepartmentAsync(it.Id));
        Assert.Equal(
            new RoleDto(inactiveRole.Id, inactiveRole.Name, inactiveRole.Code),
            await service.GetByIdAsync(inactiveRole.Id)
        );
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));

        ahmed.OrganizationalUnitId = it.Id;
        await _context.SaveChangesAsync();

        Assert.Equal(
            accountant.Id,
            Assert.Single(await service.GetByDepartmentAsync(finance.Id)).Id
        );
        Assert.Equal(
            new[] { accountant.Id, manager.Id },
            (await service.GetByDepartmentAsync(it.Id)).Select(role => role.Id)
        );
    }

    [Fact]
    public async Task UserSearch_IntersectsDepartmentRoleAndTextFilters()
    {
        var finance = new OrganizationalUnit { Name = "Finance" };
        var it = new OrganizationalUnit { Name = "IT" };
        var accountant = new Role { Name = "Accountant", Code = "ACCOUNTANT" };
        var manager = new Role { Name = "Department Manager", Code = "MANAGER" };
        var retiredRole = new Role
        {
            Name = "Retired role",
            Code = "RETIRED",
            IsActive = false,
        };
        var ahmed = AddEmployee("Ahmed", finance, manager, accountant, retiredRole);
        var mohamed = AddEmployee("Mohamed", finance, accountant);
        var sara = AddEmployee("Sara", finance);
        var omar = AddEmployee("Omar", it, accountant);
        AddEmployee("Inactive", finance, accountant).IsActive = false;
        await _context.SaveChangesAsync();

        var service = new UserService(new UserRepository(_context));
        Assert.Equal(
            new[] { ahmed.Id, mohamed.Id, sara.Id },
            (await service.SearchAsync(null, departmentId: finance.Id)).Select(user => user.Id)
        );
        Assert.Equal(
            new[] { ahmed.Id, mohamed.Id, omar.Id },
            (await service.SearchAsync(null, roleId: accountant.Id)).Select(user => user.Id)
        );
        Assert.Equal(
            new[] { ahmed.Id, mohamed.Id },
            (await service.SearchAsync(null, finance.Id, accountant.Id)).Select(user => user.Id)
        );
        Assert.Equal(
            ahmed.Id,
            Assert
                .Single(
                    await service.SearchAsync(" ahmed@example.test ", finance.Id, accountant.Id)
                )
                .Id
        );
        Assert.Empty(await service.SearchAsync("Sara", finance.Id, accountant.Id));
        Assert.Empty(await service.SearchAsync(null, roleId: retiredRole.Id));
        Assert.Empty(await service.SearchAsync(null, roleId: Guid.NewGuid()));
        Assert.Empty(await service.SearchAsync(null, departmentId: Guid.NewGuid()));
    }

    private User AddEmployee(string name, OrganizationalUnit unit, params Role[] roles)
    {
        var user = new User
        {
            FullName = name,
            Email = $"{name.ToLowerInvariant().Replace(' ', '.')}@example.test",
            OrganizationalUnit = unit,
            UserRoles = roles.Select(role => new UserRole { Role = role }).ToList(),
        };
        _context.Users.Add(user);
        return user;
    }
}

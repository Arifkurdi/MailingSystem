using MailingSystem.Core.Constants;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MailingSystem.Tests.Services;

public class OrganizationalRolePersistenceTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261216080733_AddMailAttachments";
    private const string OrganizationalRolesMigration = "20261217082103_AddOrganizationalRoles";
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");

    public async Task InitializeAsync() => await _connection.OpenAsync();

    public Task DisposeAsync() => _connection.DisposeAsync().AsTask();

    [Fact]
    public async Task PersistsMultipleRolesAndCascadesMembershipsWhenEmployeeIsDeleted()
    {
        await using var db = await OpenMigratedContextAsync();
        var user = new User
        {
            FullName = "Finance manager",
            Email = "manager@example.test",
            OrganizationalUnit = new OrganizationalUnit { Name = "Finance" },
            UserRoles =
            {
                new UserRole
                {
                    Role = new Role { Name = "Manager", Code = " manager " },
                },
                new UserRole
                {
                    Role = new Role { Name = "Accountant", Code = "accountant" },
                },
            },
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(
            new[] { "ACCOUNTANT", "MANAGER" },
            await db
                .UserRoles.Where(membership => membership.UserId == user.Id)
                .OrderBy(membership => membership.Role.Code)
                .Select(membership => membership.Role.Code)
                .ToListAsync()
        );

        db.Users.Remove(await db.Users.SingleAsync());
        await db.SaveChangesAsync();

        Assert.Empty(await db.UserRoles.ToListAsync());
        Assert.Equal(2, await db.Roles.CountAsync());
    }

    [Fact]
    public async Task RejectsDuplicateRoleCodeAfterNormalization()
    {
        await using var db = await OpenMigratedContextAsync();
        db.Roles.Add(new Role { Name = "First", Code = "MANAGER" });
        await db.SaveChangesAsync();
        db.Roles.Add(new Role { Name = "Second", Code = " manager " });

        await AssertConstraintAsync(db, 2067);
    }

    [Theory]
    [InlineData(false, 1555)]
    [InlineData(true, 1811)]
    public async Task EnforcesMembershipConstraints(bool deleteRole, int expectedCode)
    {
        await using var db = await OpenMigratedContextAsync();
        var user = FinanceManager();
        var role = new Role { Name = "Manager", Code = RoleCodes.Manager };
        db.UserRoles.Add(new UserRole { User = user, Role = role });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        if (deleteRole)
            db.Roles.Remove(await db.Roles.SingleAsync());
        else
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        await AssertConstraintAsync(db, expectedCode);
    }

    [Fact]
    public async Task DevelopmentSeedingBackfillsExistingDirectoryAndCanBeRepeated()
    {
        await using var db = await OpenMigratedContextAsync();
        var manager = FinanceManager();
        var existingRole = new Role { Name = "Existing label", Code = RoleCodes.Manager };
        db.Users.Add(manager);
        db.Roles.Add(existingRole);
        await db.SaveChangesAsync();

        await DatabaseSeeder.SeedAsync(db, manager.Id);
        db.ChangeTracker.Clear();
        await DatabaseSeeder.SeedAsync(db, manager.Id);

        Assert.Equal(manager.Id, (await db.Users.SingleAsync()).Id);
        Assert.Equal(6, await db.Roles.CountAsync());
        Assert.Equal(
            "Existing label",
            (await db.Roles.SingleAsync(role => role.Id == existingRole.Id)).Name
        );
        Assert.Equal(
            new[] { "ACCOUNTANT", "MANAGER" },
            await db
                .UserRoles.Where(membership => membership.UserId == manager.Id)
                .OrderBy(membership => membership.Role.Code)
                .Select(membership => membership.Role.Code)
                .ToListAsync()
        );
        Assert.Equal(2, await db.UserRoles.CountAsync());
    }

    [Fact]
    public async Task UpgradePreservesDirectoryCorrespondenceAndPublishedBpmn()
    {
        await using var db = OpenContext();
        await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        var manager = FinanceManager();
        var mail = new Mail { SenderId = manager.Id, Subject = "Existing correspondence" };
        var version = new WorkflowVersion
        {
            CreatedById = manager.Id,
            Status = WorkflowVersionStatus.Published,
            BpmnXml = "<definitions><process><userTask id=\"review\" /></process></definitions>",
            WorkflowDefinition = new WorkflowDefinition
            {
                Name = "Existing workflow",
                CreatedById = manager.Id,
            },
        };
        db.AddRange(manager, mail, version.WorkflowDefinition);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO WorkflowVersions (Id, WorkflowDefinitionId, VersionNumber, BpmnXml, Status, CreatedById, CreatedAt, Version)
            VALUES ({version.Id}, {version.WorkflowDefinition.Id}, 1, {version.BpmnXml}, {(int)
                version.Status},
                    {manager.Id}, {version.CreatedAt}, {version.Version});
            """
        );
        db.ChangeTracker.Clear();

        await db.GetService<IMigrator>().MigrateAsync(OrganizationalRolesMigration);

        Assert.Equal(manager.Id, (await db.Users.SingleAsync()).Id);
        Assert.Equal(mail.Subject, (await db.Mails.SingleAsync()).Subject);
        var storedVersion = await db.WorkflowVersions.SingleAsync();
        Assert.Equal(version.BpmnXml, storedVersion.BpmnXml);
        Assert.Equal(WorkflowVersionStatus.Published, storedVersion.Status);
        Assert.Empty(await db.Roles.ToListAsync());
        Assert.Empty(await db.UserRoles.ToListAsync());
    }

    private AppDbContext OpenContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private async Task<AppDbContext> OpenMigratedContextAsync()
    {
        var db = OpenContext();
        await db.Database.MigrateAsync();
        return db;
    }

    private static User FinanceManager() =>
        new()
        {
            FullName = "Finance manager",
            Email = "finance.manager@example.com",
            OrganizationalUnit = new OrganizationalUnit { Name = "Finance" },
        };

    private static async Task AssertConstraintAsync(AppDbContext db, int expectedCode)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(
            expectedCode,
            Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode
        );
    }
}

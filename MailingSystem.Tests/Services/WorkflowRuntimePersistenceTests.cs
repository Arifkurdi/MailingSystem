using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MailingSystem.Tests.Services;

public class WorkflowRuntimePersistenceTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261208180359_AddWorkflowVersionConstraints";
    private const string BeforeAssignmentRulesRemoval = "20261217094043_AddWorkflowTaskDelegation";
    private const int ForeignKeyViolation = 787;
    private const int ForeignKeyRestrictViolation = 1811; // SQLite implements ON DELETE RESTRICT as a trigger.
    private const int UniqueViolation = 2067;
    private const int CheckViolation = 275;

    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private readonly Guid _unitId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _mailId = Guid.NewGuid();
    private readonly Guid _workflowVersionId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var db = OpenContext();
        await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);

        db.Users.Add(
            new User
            {
                Id = _userId,
                FullName = "Test employee",
                Email = "runtime@example.test",
                OrganizationalUnit = new OrganizationalUnit { Id = _unitId, Name = "HR" },
            }
        );
        var definition = new WorkflowDefinition { Name = "Resignation", CreatedById = _userId };
        db.WorkflowDefinitions.Add(definition);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO Mails (Id, Title, Subject, Body, SenderId, Status, CreatedAt, Version)
            VALUES ({_mailId}, '', 'Resignation request', 'Please review my request.',
                    {_userId}, {(int)MailStatus.Draft}, {DateTime.UtcNow}, {Guid.NewGuid()});
            """
        );
        await db.Database.MigrateAsync();
        db.WorkflowVersions.Add(
            new WorkflowVersion
            {
                Id = _workflowVersionId,
                WorkflowDefinitionId = definition.Id,
                CreatedById = _userId,
            }
        );
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => _connection.DisposeAsync().AsTask();

    [Fact]
    public async Task ExistingCorrespondenceCanBeRetrievedAfterUpgrade()
    {
        await using var db = OpenContext();
        var engine = new WorkflowEngine(db, new BpmnParser(new BpmnValidator()));
        var mail = await new MailService(
            new MailRepository(db, new WorkflowTaskAccess(db)),
            engine,
            new NotificationService(new NotificationRepository(db, new WorkflowTaskAccess(db)))
        ).GetByIdAsync(_mailId, _userId);

        Assert.NotNull(mail);
        Assert.Equal("Resignation request", mail.Subject);
        Assert.Equal("Please review my request.", mail.Body);
        Assert.Null(mail.SelectedWorkflowVersionId);
    }

    [Fact]
    public async Task AssignmentRulesMigrationRejectsLegacyVersionsWithoutDeletingData()
    {
        await using var db = OpenContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeAssignmentRulesRemoval);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE WorkflowVersions SET AssignmentSemanticsVersion = 1 WHERE Id = {_workflowVersionId};
            UPDATE Mails SET SelectedWorkflowVersionId = {_workflowVersionId} WHERE Id = {_mailId};
            """
        );
        var instance = NewInstance();
        db.WorkflowInstances.Add(instance);
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<SqliteException>(() => migrator.MigrateAsync());
        Assert.Contains("Remove legacy workflow versions", error.Message);
        Assert.Equal(_workflowVersionId, (await db.WorkflowVersions.SingleAsync()).Id);
        Assert.Equal(instance.Id, (await db.WorkflowInstances.SingleAsync()).Id);
        Assert.Equal(_workflowVersionId, (await db.Mails.SingleAsync()).SelectedWorkflowVersionId);
    }

    [Fact]
    public async Task DelegationConstraintsRejectSelfDelegationIncompleteRevocationAndSecondActiveRecord()
    {
        var instance = await CreateInstanceAsync();
        var task = await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        var colleague = new User
        {
            FullName = "Delegate",
            Email = "delegate@example.test",
            OrganizationalUnitId = _unitId,
        };
        db.Users.Add(colleague);
        await db.SaveChangesAsync();
        var delegation = new WorkflowTaskDelegation
        {
            WorkflowTaskId = task.Id,
            DelegatedById = _userId,
            DelegatedToId = _userId,
        };
        db.WorkflowTaskDelegations.Add(delegation);
        await AssertConstraintAsync(db, CheckViolation);
        delegation.DelegatedToId = colleague.Id;
        delegation.RevokedAt = DateTime.UtcNow;
        await AssertConstraintAsync(db, CheckViolation);
        delegation.RevokedAt = null;
        await db.SaveChangesAsync();

        db.WorkflowTaskDelegations.Add(
            new WorkflowTaskDelegation
            {
                WorkflowTaskId = task.Id,
                DelegatedById = colleague.Id,
                DelegatedToId = _userId,
            }
        );
        await AssertConstraintAsync(db, UniqueViolation);
    }

    [Fact]
    public async Task EffectiveDelegateForeignKeyRejectsAnUnknownUser()
    {
        var instance = await CreateInstanceAsync();
        var task = await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        var tracked = await db.WorkflowTasks.SingleAsync(item => item.Id == task.Id);
        tracked.DelegatedToUserId = Guid.NewGuid();
        await AssertConstraintAsync(db, ForeignKeyViolation);
    }

    [Fact]
    public async Task InstancePersistsWithExistingMailAndVersion()
    {
        var instance = await CreateInstanceAsync();
        await using var db = OpenContext();
        var stored = await db.WorkflowInstances.SingleAsync();

        Assert.Equal(instance.Id, stored.Id);
        Assert.Equal(_mailId, stored.MailId);
        Assert.Equal(_workflowVersionId, stored.WorkflowVersionId);
        Assert.Equal(_userId, stored.StartedById);
        Assert.Equal(WorkflowInstanceStatus.Running, stored.Status);
    }

    [Fact]
    public async Task InstanceRejectsMissingMail()
    {
        await using var db = OpenContext();
        var instance = NewInstance();
        instance.MailId = Guid.NewGuid();
        db.WorkflowInstances.Add(instance);

        await AssertConstraintAsync(db, ForeignKeyViolation);
    }

    [Fact]
    public async Task InstanceRejectsDuplicateMail()
    {
        await CreateInstanceAsync();
        await using var db = OpenContext();
        db.WorkflowInstances.Add(NewInstance());

        await AssertConstraintAsync(db, UniqueViolation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TaskPersistsWithExactlyOneAssignee(bool assignUser)
    {
        var instance = await CreateInstanceAsync();
        await using var db = OpenContext();
        var task = NewUserTask(instance.Id, "review");
        task.AssignedUserId = assignUser ? _userId : null;
        task.AssignedUnitId = assignUser ? null : _unitId;
        db.WorkflowTasks.Add(task);
        await db.SaveChangesAsync();

        var stored = await db.WorkflowTasks.AsNoTracking().SingleAsync();
        Assert.Equal(task.AssignedUserId, stored.AssignedUserId);
        Assert.Equal(task.AssignedUnitId, stored.AssignedUnitId);
        Assert.Equal(WorkflowTaskStatus.Pending, stored.Status);
        Assert.Null(stored.Outcome);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TaskRejectsMissingOrDualAssignment(bool assignBoth)
    {
        var instance = await CreateInstanceAsync();
        await using var db = OpenContext();
        var task = NewUserTask(instance.Id, "review");
        task.AssignedUserId = assignBoth ? _userId : null;
        task.AssignedUnitId = assignBoth ? _unitId : null;
        db.WorkflowTasks.Add(task);

        await AssertConstraintAsync(db, CheckViolation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RoleAssignmentRequiresDepartmentAndRestrictsRoleDeletion(
        bool assignSpecificUser
    )
    {
        var instance = await CreateInstanceAsync();
        await using var db = OpenContext();
        var task = NewUserTask(instance.Id, "review");
        var role = new Role { Name = "Auditor", Code = "AUDITOR" };
        task.AssignedUserId = assignSpecificUser ? _userId : null;
        task.AssignedRole = role;
        db.WorkflowTasks.Add(task);
        await AssertConstraintAsync(db, CheckViolation);

        task.AssignedUnitId = _unitId;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(role.Id, (await db.WorkflowTasks.SingleAsync()).AssignedRoleId);
        db.ChangeTracker.Clear();
        db.Roles.Remove(await db.Roles.SingleAsync());
        await AssertConstraintAsync(db, ForeignKeyRestrictViolation);
    }

    [Fact]
    public async Task TaskRejectsSecondPendingTaskForInstance()
    {
        var instance = await CreateInstanceAsync();
        await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        db.WorkflowTasks.Add(NewUserTask(instance.Id, "next"));

        await AssertConstraintAsync(db, UniqueViolation);
    }

    [Fact]
    public async Task TaskRejectsDuplicateBpmnElementEvenAfterCompletion()
    {
        var instance = await CreateInstanceAsync();
        var task = await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        var current = await db.WorkflowTasks.SingleAsync();
        CompleteTask(current);
        await db.SaveChangesAsync();
        db.WorkflowTasks.Add(NewUserTask(instance.Id, task.BpmnElementId));

        await AssertConstraintAsync(db, UniqueViolation);
    }

    [Fact]
    public async Task CompletingCurrentTaskAllowsNextPendingTaskInSameTransaction()
    {
        var instance = await CreateInstanceAsync();
        await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var current = await db.WorkflowTasks.SingleAsync();
        CompleteTask(current);
        await db.SaveChangesAsync();
        var next = NewUserTask(instance.Id, "next");
        db.WorkflowTasks.Add(next);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        await using var read = OpenContext();
        var tasks = await read.WorkflowTasks.ToListAsync();
        Assert.Equal(
            WorkflowTaskOutcome.Approved,
            Assert.Single(tasks, x => x.Status == WorkflowTaskStatus.Completed).Outcome
        );
        Assert.Equal(next.Id, Assert.Single(tasks, x => x.Status == WorkflowTaskStatus.Pending).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InstancePreventsDeletionOfReferencedMailOrVersion(bool deleteMail)
    {
        await CreateInstanceAsync();
        await using var db = OpenContext();
        if (deleteMail)
            db.Mails.Remove(await db.Mails.SingleAsync());
        else
            db.WorkflowVersions.Remove(await db.WorkflowVersions.SingleAsync());

        await AssertConstraintAsync(db, ForeignKeyRestrictViolation);
    }

    [Fact]
    public async Task TaskRejectsStaleConcurrencyToken()
    {
        var instance = await CreateInstanceAsync();
        await CreateTaskAsync(instance.Id);
        await using var first = OpenContext();
        await using var second = OpenContext();
        var current = await first.WorkflowTasks.SingleAsync();
        var stale = await second.WorkflowTasks.SingleAsync();

        CompleteTask(current);
        await first.SaveChangesAsync();
        CompleteTask(stale);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task InstanceRejectsStaleConcurrencyToken()
    {
        await CreateInstanceAsync();
        await using var first = OpenContext();
        await using var second = OpenContext();
        var current = await first.WorkflowInstances.SingleAsync();
        var stale = await second.WorkflowInstances.SingleAsync();

        current.Status = WorkflowInstanceStatus.Waiting;
        current.Version = Guid.NewGuid();
        await first.SaveChangesAsync();
        stale.Status = WorkflowInstanceStatus.Cancelled;
        stale.Version = Guid.NewGuid();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task HistoryPersistsAutomaticAndEmployeeEvents()
    {
        var instance = await CreateInstanceAsync();
        var task = await CreateTaskAsync(instance.Id);
        await using var db = OpenContext();
        db.WorkflowHistory.AddRange(
            new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                EventType = WorkflowEventType.NodeEntered,
            },
            new WorkflowHistory
            {
                WorkflowInstanceId = instance.Id,
                WorkflowTaskId = task.Id,
                PerformedById = _userId,
                BpmnElementId = task.BpmnElementId,
                EventType = WorkflowEventType.TaskCompleted,
                Description = "Reviewed by HR",
            }
        );
        await db.SaveChangesAsync();

        var history = await db
            .WorkflowHistory.AsNoTracking()
            .Where(x => x.WorkflowInstanceId == instance.Id)
            .ToListAsync();
        var automatic = Assert.Single(history, x => x.EventType == WorkflowEventType.NodeEntered);
        Assert.Null(automatic.WorkflowTaskId);
        Assert.Null(automatic.PerformedById);
        var manual = Assert.Single(history, x => x.EventType == WorkflowEventType.TaskCompleted);
        Assert.Equal(task.Id, manual.WorkflowTaskId);
        Assert.Equal(_userId, manual.PerformedById);
        Assert.Equal("Reviewed by HR", manual.Description);
    }

    private AppDbContext OpenContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private WorkflowInstance NewInstance() =>
        new()
        {
            MailId = _mailId,
            WorkflowVersionId = _workflowVersionId,
            StartedById = _userId,
        };

    private async Task<WorkflowInstance> CreateInstanceAsync()
    {
        await using var db = OpenContext();
        var instance = NewInstance();
        db.WorkflowInstances.Add(instance);
        await db.SaveChangesAsync();
        return instance;
    }

    private WorkflowTask NewUserTask(Guid instanceId, string elementId) =>
        new()
        {
            WorkflowInstanceId = instanceId,
            BpmnElementId = elementId,
            Name = "Approval",
            AssignedUserId = _userId,
        };

    private async Task<WorkflowTask> CreateTaskAsync(Guid instanceId)
    {
        await using var db = OpenContext();
        var task = NewUserTask(instanceId, "review");
        db.WorkflowTasks.Add(task);
        await db.SaveChangesAsync();
        return task;
    }

    private void CompleteTask(WorkflowTask task)
    {
        task.Status = WorkflowTaskStatus.Completed;
        task.Outcome = WorkflowTaskOutcome.Approved;
        task.CompletedById = _userId;
        task.CompletedAt = DateTime.UtcNow;
        task.Version = Guid.NewGuid();
    }

    private static async Task AssertConstraintAsync(AppDbContext db, int expectedCode)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(
            expectedCode,
            Assert.IsType<SqliteException>(error.InnerException).SqliteExtendedErrorCode
        );
    }
}

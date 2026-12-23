using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Workflows.Execution;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public class WorkflowEngineTests : IAsyncLifetime
{
    private static readonly Guid HrUnit = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid ItUnit = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid FinanceUnit = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly string ResignationXml = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "resignation-workflow.bpmn")
    );

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory(
        "workflow-engine-"
    );
    private readonly Guid _sender = Guid.NewGuid();
    private readonly Guid _hr = Guid.NewGuid();
    private readonly Guid _secondHr = Guid.NewGuid();
    private readonly Guid _inactiveHr = Guid.NewGuid();
    private readonly Guid _childMember = Guid.NewGuid();
    private readonly Guid _it = Guid.NewGuid();
    private readonly Guid _finance = Guid.NewGuid();
    private readonly Guid _mail = Guid.NewGuid();
    private readonly Guid _version = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await using var db = OpenContext();
        await db.Database.MigrateAsync();
        var administration = new OrganizationalUnit { Name = "Administration" };
        var child = new OrganizationalUnit { Name = "HR Operations", ParentId = HrUnit };
        db.OrganizationalUnits.AddRange(
            administration,
            child,
            new OrganizationalUnit { Id = HrUnit, Name = "HR" },
            new OrganizationalUnit { Id = ItUnit, Name = "IT" },
            new OrganizationalUnit { Id = FinanceUnit, Name = "Finance" }
        );
        db.Users.AddRange(
            Employee(_sender, administration.Id),
            Employee(_hr, HrUnit),
            Employee(_secondHr, HrUnit),
            Employee(_inactiveHr, HrUnit, active: false),
            Employee(_childMember, child.Id),
            Employee(_it, ItUnit),
            Employee(_finance, FinanceUnit)
        );
        var manager = new Role { Name = "Manager", Code = RoleCodes.Manager };
        db.UserRoles.AddRange(
            new[] { _hr, _secondHr, _inactiveHr, _childMember, _it, _finance }.Select(
                id => new UserRole { UserId = id, Role = manager }
            )
        );
        db.Mails.Add(
            new Mail
            {
                Id = _mail,
                SenderId = _sender,
                Subject = "Resignation request",
                SelectedWorkflowVersionId = _version,
                Status = MailStatus.Sent,
                SentAt = DateTime.UtcNow,
            }
        );
        db.WorkflowVersions.Add(
            new WorkflowVersion
            {
                Id = _version,
                BpmnXml = ResignationXml,
                CreatedById = _sender,
                Status = WorkflowVersionStatus.Published,
                PublishedAt = DateTime.UtcNow,
                WorkflowDefinition = new WorkflowDefinition
                {
                    Name = "Resignation",
                    CreatedById = _sender,
                },
            }
        );
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync()
    {
        _directory.Delete(recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ResignationApprovalsPersistTasksTransitionsAndTerminalHistory()
    {
        var started = await StartAsync();
        var hr = await AssertPendingAsync(started, "HRApproval", HrUnit);
        var originalVersion = (await ReadInstanceAsync()).Version;
        var it = await AssertPendingAsync(
            await CompleteAsync(hr, _hr, comment: "  Reviewed  "),
            "ITApproval",
            ItUnit
        );
        var finance = await AssertPendingAsync(
            await CompleteAsync(it, _it),
            "FinanceApproval",
            FinanceUnit
        );
        var result = await CompleteAsync(finance, _finance);

        Assert.Equal(
            new WorkflowExecutionResult(
                started.InstanceId,
                WorkflowInstanceStatus.Completed,
                "ApprovedEnd",
                null
            ),
            result
        );
        await using var db = OpenContext();
        var instance = await db.WorkflowInstances.SingleAsync();
        Assert.Equal(
            (_mail, _version, _sender),
            (instance.MailId, instance.WorkflowVersionId, instance.StartedById)
        );
        Assert.NotEqual(originalVersion, instance.Version);
        Assert.NotNull(instance.CompletedAt);
        var tasks = await db.WorkflowTasks.ToListAsync();
        Assert.Equal(3, tasks.Count);
        Assert.All(tasks, task =>
        {
            Assert.Equal(WorkflowTaskStatus.Completed, task.Status);
            Assert.Equal(WorkflowTaskOutcome.Approved, task.Outcome);
            Assert.NotNull(task.CompletedAt);
        });
        var completedHr = Assert.Single(tasks, task => task.Id == hr.Id);
        Assert.Equal("Reviewed", completedHr.Comment);
        Assert.NotEqual(hr.Version, completedHr.Version);

        var history = await db.WorkflowHistory.ToListAsync();
        Assert.All(history, entry => Assert.Equal(instance.Id, entry.WorkflowInstanceId));
        Assert.Equal(
            _sender,
            Assert
                .Single(history, entry => entry.EventType == WorkflowEventType.InstanceStarted)
                .PerformedById
        );
        var expectedFlows = new[]
        {
            "Begin",
            "FinanceAccept",
            "HRAccept",
            "ITAccept",
            "ReviewFinance",
            "ReviewHR",
            "ReviewIT",
        };
        Assert.Equal(
            expectedFlows,
            history
                .Where(entry => entry.EventType == WorkflowEventType.TransitionTaken)
                .Select(entry => entry.BpmnElementId)
                .Order(StringComparer.Ordinal)
        );
        var expectedActors = new Dictionary<Guid, Guid>
        {
            [hr.Id] = _hr,
            [it.Id] = _it,
            [finance.Id] = _finance,
        };
        var taskEvents = history
            .Where(entry => entry.EventType == WorkflowEventType.TaskCompleted)
            .ToList();
        Assert.Equal(3, taskEvents.Count);
        foreach (var entry in taskEvents)
        {
            Assert.Equal(expectedActors[entry.WorkflowTaskId!.Value], entry.PerformedById);
            Assert.Equal(
                entry.BpmnElementId,
                tasks.Single(task => task.Id == entry.WorkflowTaskId).BpmnElementId
            );
        }
        Assert.Equal(
            "ApprovedEnd",
            Assert
                .Single(history, entry => entry.EventType == WorkflowEventType.InstanceCompleted)
                .BpmnElementId
        );
        Assert.Equal(8, history.Count(entry => entry.EventType == WorkflowEventType.NodeEntered));
        Assert.Equal(3, history.Count(entry => entry.EventType == WorkflowEventType.TaskCreated));
    }

    [Theory]
    [InlineData(false, "HRDecline", 1)]
    [InlineData(true, "FinanceDecline", 3)]
    public async Task RejectionTakesTheConfiguredBranch(
        bool rejectFinalTask,
        string flowId,
        int taskCount
    )
    {
        var started = await StartAsync();
        var task = await ReadTaskAsync(started.PendingTaskId!.Value);
        if (rejectFinalTask)
        {
            var it = await CompleteAsync(task, _hr);
            var finance = await CompleteAsync(await ReadTaskAsync(it.PendingTaskId!.Value), _it);
            task = await ReadTaskAsync(finance.PendingTaskId!.Value);
        }

        var result = await CompleteAsync(
            task,
            rejectFinalTask ? _finance : _hr,
            WorkflowTaskOutcome.Rejected
        );

        Assert.Equal(
            new WorkflowExecutionResult(
                started.InstanceId,
                WorkflowInstanceStatus.Rejected,
                "RejectedEnd",
                null
            ),
            result
        );
        await using var db = OpenContext();
        Assert.Equal(taskCount, await db.WorkflowTasks.CountAsync());
        Assert.False(
            await db.WorkflowTasks.AnyAsync(item => item.Status == WorkflowTaskStatus.Pending)
        );
        Assert.NotNull((await db.WorkflowInstances.SingleAsync()).CompletedAt);
        Assert.True(
            await db.WorkflowHistory.AnyAsync(entry =>
                entry.EventType == WorkflowEventType.TransitionTaken
                && entry.BpmnElementId == flowId
            )
        );
        Assert.True(
            await db.WorkflowHistory.AnyAsync(entry =>
                entry.EventType == WorkflowEventType.InstanceRejected
            )
        );
    }

    [Theory]
    [InlineData(WorkflowVersionStatus.Draft, true)]
    [InlineData(WorkflowVersionStatus.Superseded, true)]
    [InlineData(WorkflowVersionStatus.Published, false)]
    public async Task StartRejectsUnavailableWorkflowVersions(
        WorkflowVersionStatus status,
        bool active
    )
    {
        await UpdateVersionAsync(version =>
        {
            version.Status = status;
            version.WorkflowDefinition.IsActive = active;
        });

        await Assert.ThrowsAsync<ValidationException>(() => StartAsync());
        await AssertNoExecutionAsync();
    }

    [Fact]
    public async Task StartRejectsIncompatiblePublishedXml()
    {
        await UpdateVersionAsync(version => version.BpmnXml = "<definitions />");

        var error = await Assert.ThrowsAsync<WorkflowValidationException>(() => StartAsync());

        Assert.False(error.Result.IsValid);
        await AssertNoExecutionAsync();
    }

    [Fact]
    public async Task StartRequiresExistingSentMailOwnedByAnActiveEmployee()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => StartAsync(_inactiveHr));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => StartAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => StartAsync(_hr));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => StartAsync(mailId: Guid.NewGuid()));
        await Assert.ThrowsAsync<ValidationException>(() => StartAsync(versionId: Guid.NewGuid()));
        await using (var db = OpenContext())
        {
            var mail = await db.Mails.SingleAsync();
            mail.Status = MailStatus.Draft;
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<KeyNotFoundException>(() => StartAsync());
        await AssertNoExecutionAsync();
    }

    [Fact]
    public async Task ExistingInstanceResumesPinnedVersionAfterSupersessionAndDisablement()
    {
        var started = await StartAsync();
        await using (var db = OpenContext())
        {
            var version = await db
                .WorkflowVersions.Include(item => item.WorkflowDefinition)
                .SingleAsync();
            version.Status = WorkflowVersionStatus.Superseded;
            version.WorkflowDefinition.IsActive = false;
            await db.SaveChangesAsync();
            db.WorkflowVersions.Add(
                new WorkflowVersion
                {
                    WorkflowDefinitionId = version.WorkflowDefinitionId,
                    VersionNumber = 2,
                    Status = WorkflowVersionStatus.Published,
                    BpmnXml = BpmnTestDiagrams.Sequential(_finance),
                    CreatedById = _sender,
                }
            );
            await db.SaveChangesAsync();
        }

        var task = await ReadTaskAsync(started.PendingTaskId!.Value);
        await AssertPendingAsync(await CompleteAsync(task, _hr), "ITApproval", ItUnit);
        Assert.Equal(_version, (await ReadInstanceAsync()).WorkflowVersionId);
    }

    [Fact]
    public async Task SharedTaskRequiresCurrentDirectActiveDepartmentMembership()
    {
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);
        await SetEmployeeAsync(_hr, employee => employee.OrganizationalUnitId = ItUnit);
        foreach (var actor in new[] { _sender, _childMember, _inactiveHr, _hr })
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CompleteAsync(task, actor));

        var result = await CompleteAsync(task, _secondHr);
        await AssertPendingAsync(result, "ITApproval", ItUnit);
        Assert.Equal(_secondHr, (await ReadTaskAsync(task.Id)).CompletedById);
    }

    [Fact]
    public async Task CompletionOnlyTaskUsesExplicitEndOutcomeAndCanTraverseAnUnconditionalGateway()
    {
        var xml = BpmnTestDiagrams
            .Sequential(_hr)
            .Replace("targetRef=\"end\"", "targetRef=\"merge\"")
            .Replace("outcome=\"approved\"", "outcome=\"rejected\"")
            .Replace(
                "</process>",
                """
                <exclusiveGateway id="merge" />
                <sequenceFlow id="finish" sourceRef="merge" targetRef="end" />
                </process>
                """
            );
        await UpdateVersionAsync(version => version.BpmnXml = xml);
        var started = await StartAsync();
        var task = await ReadTaskAsync(started.PendingTaskId!.Value);
        Assert.Equal(_hr, task.AssignedUserId);
        Assert.Null(task.AssignedUnitId);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CompleteAsync(task, _secondHr));
        await Assert.ThrowsAsync<ValidationException>(() =>
            CompleteAsync(task, _hr, WorkflowTaskOutcome.Rejected)
        );
        await SetEmployeeAsync(_hr, employee => employee.OrganizationalUnitId = ItUnit);

        var result = await CompleteAsync(task, _hr);

        Assert.Equal(
            new WorkflowExecutionResult(
                started.InstanceId,
                WorkflowInstanceStatus.Rejected,
                "end",
                null
            ),
            result
        );
        Assert.Equal(WorkflowTaskOutcome.Approved, (await ReadTaskAsync(task.Id)).Outcome);
    }

    [Fact]
    public async Task CompletionRejectsInvalidInputsAndRepeatedDecisions()
    {
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);
        await Assert.ThrowsAsync<ValidationException>(() =>
            CompleteAsync(task, _hr, (WorkflowTaskOutcome)42)
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            CompleteAsync(task, _hr, comment: new string('x', 2001))
        );
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            CompleteAsync(task, _hr, version: Guid.NewGuid())
        );

        await CompleteAsync(task, _hr);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => CompleteAsync(task, _hr));
        var completed = await ReadTaskAsync(task.Id);
        await Assert.ThrowsAsync<ValidationException>(() => CompleteAsync(completed, _hr));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnavailableSuccessorAssignmentRollsBackAndCanBeRetried(
        bool assignSpecificEmployee
    )
    {
        if (assignSpecificEmployee)
        {
            await UpdateVersionAsync(version =>
                version.BpmnXml = ResignationXml.Replace(
                    $"""assignmentType="department" assignedDepartment="{ItUnit:D}" />""",
                    $"""assignmentType="user" assignedUser="{_it:D}" />"""
                )
            );
        }

        var started = await StartAsync();
        var task = await ReadTaskAsync(started.PendingTaskId!.Value);
        var instanceVersion = (await ReadInstanceAsync()).Version;
        await SetEmployeeAsync(_it, employee => employee.IsActive = false);

        var error = await Assert.ThrowsAsync<ValidationException>(() => CompleteAsync(task, _hr));

        Assert.Contains(
            assignSpecificEmployee ? "employee is unavailable" : "no eligible employees",
            error.Message
        );
        await AssertRolledBackAsync(task, instanceVersion);
        await SetEmployeeAsync(_it, employee => employee.IsActive = true);
        var resumed = await CompleteAsync(task, _hr);
        Assert.Equal("ITApproval", resumed.CurrentNodeId);
        var successor = await ReadTaskAsync(resumed.PendingTaskId!.Value);
        Assert.Equal(assignSpecificEmployee ? _it : (Guid?)null, successor.AssignedUserId);
        Assert.Equal(assignSpecificEmployee ? (Guid?)null : ItUnit, successor.AssignedUnitId);
    }

    [Fact]
    public async Task RoleHandoffRollsBackWhenMembershipIsRevokedBeforeTheDecision()
    {
        var role = new Role { Name = "Auditor", Code = "AUDITOR" };
        await using (var db = OpenContext())
        {
            db.UserRoles.Add(new UserRole { UserId = _it, Role = role });
            await db.SaveChangesAsync();
        }
        await UpdateVersionAsync(version =>
            version.BpmnXml = ResignationXml.Replace(
                $"""assignmentType="department" assignedDepartment="{ItUnit:D}" />""",
                $"""assignmentType="role" assignedDepartment="{ItUnit:D}" assignedRole="{role.Id}" />"""
            )
        );
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);
        var instance = await ReadInstanceAsync();
        await using (var db = OpenContext())
        {
            db.UserRoles.Remove(
                await db.UserRoles.SingleAsync(membership => membership.RoleId == role.Id)
            );
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<ValidationException>(() => CompleteAsync(task, _hr));
        await AssertRolledBackAsync(task, instance.Version);
        await using (var db = OpenContext())
        {
            Assert.False(await db.Notifications.AnyAsync(item => item.UserId == _it));
            db.UserRoles.Add(new UserRole { UserId = _it, RoleId = role.Id });
            await db.SaveChangesAsync();
        }

        var result = await CompleteAsync(task, _hr);
        var successor = await ReadTaskAsync(result.PendingTaskId!.Value);
        Assert.Equal(role.Id, successor.AssignedRoleId);
    }

    [Fact]
    public async Task TwoEligibleRoleMembersCannotBothCompleteTheSameTask()
    {
        var role = new Role { Name = "Auditor", Code = "AUDITOR" };
        await using (var db = OpenContext())
        {
            db.UserRoles.AddRange(
                new[] { _hr, _secondHr }.Select(id => new UserRole { UserId = id, Role = role })
            );
            await db.SaveChangesAsync();
        }
        await UpdateVersionAsync(version =>
            version.BpmnXml = ResignationXml.Replace(
                $"""assignmentType="department" assignedDepartment="{HrUnit:D}" />""",
                $"""assignmentType="role" assignedDepartment="{HrUnit:D}" assignedRole="{role.Id}" />"""
            )
        );
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);

        var attempts = await RaceAsync(
            () => CompleteAsync(task, _hr),
            () => CompleteAsync(task, _secondHr)
        );

        Assert.Single(attempts, error => error is null);
        Assert.IsType<DbUpdateConcurrencyException>(
            Assert.Single(attempts, error => error is not null)
        );
        await using var verify = OpenContext();
        Assert.Single(
            await verify
                .WorkflowHistory.Where(entry => entry.EventType == WorkflowEventType.TaskCompleted)
                .ToListAsync()
        );
        Assert.Equal(
            "ITApproval",
            (
                await verify.WorkflowTasks.SingleAsync(item =>
                    item.Status == WorkflowTaskStatus.Pending
                )
            ).BpmnElementId
        );
    }

    [Fact]
    public async Task FailedSuccessorInsertRollsBackBothSaves()
    {
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);
        var instanceVersion = (await ReadInstanceAsync()).Version;
        await using var db = OpenContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER fail_successor BEFORE INSERT ON WorkflowTasks
            WHEN NEW.BpmnElementId = 'ITApproval'
            BEGIN
                SELECT RAISE(ABORT, 'forced successor insert failure');
            END;
            """
        );

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => CompleteAsync(task, _hr));

        Assert.Contains("forced successor insert failure", error.InnerException!.Message);
        await AssertRolledBackAsync(task, instanceVersion);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_successor;");
        await AssertPendingAsync(await CompleteAsync(task, _hr), "ITApproval", ItUnit);
    }

    [Fact]
    public async Task ConcurrentStartsCommitOnlyOneInstance()
    {
        var failures = await RaceAsync(() => StartAsync(), () => StartAsync());

        Assert.Single(failures, failure => failure is null);
        var loser = Assert.Single(failures, failure => failure is not null);
        Assert.True(
            loser is DbUpdateConcurrencyException
                || loser
                    is ValidationException
                    {
                        Message: "This correspondence already has a workflow."
                    },
            loser!.ToString()
        );
        await Assert.ThrowsAsync<ValidationException>(() => StartAsync());
        await using var db = OpenContext();
        Assert.Equal(1, await db.WorkflowInstances.CountAsync());
        Assert.Equal(1, await db.WorkflowTasks.CountAsync());
        Assert.Equal(5, await db.WorkflowHistory.CountAsync());
    }

    [Theory]
    [InlineData(WorkflowTaskOutcome.Approved)]
    [InlineData(WorkflowTaskOutcome.Rejected)]
    public async Task ConcurrentDecisionsCommitOnlyOneOutcomeAndItsBranch(
        WorkflowTaskOutcome otherOutcome
    )
    {
        var task = await ReadTaskAsync((await StartAsync()).PendingTaskId!.Value);
        var failures = await RaceAsync(
            () => CompleteAsync(task, _hr),
            () => CompleteAsync(task, _secondHr, otherOutcome)
        );

        Assert.Single(failures, failure => failure is null);
        Assert.IsType<DbUpdateConcurrencyException>(
            Assert.Single(failures, failure => failure is not null)
        );
        await using var db = OpenContext();
        var winner = await db.WorkflowTasks.SingleAsync(item => item.Id == task.Id);
        var instance = await db.WorkflowInstances.SingleAsync();
        if (winner.Outcome == WorkflowTaskOutcome.Rejected)
        {
            Assert.Equal(WorkflowInstanceStatus.Rejected, instance.Status);
            Assert.Equal("RejectedEnd", instance.CurrentNodeId);
            Assert.Single(await db.WorkflowTasks.ToListAsync());
            Assert.Equal(_secondHr, winner.CompletedById);
            Assert.Single(
                await db
                    .Notifications.Where(item => item.Type == NotificationType.WorkflowCancelled)
                    .ToListAsync()
            );
        }
        else
        {
            Assert.Equal(WorkflowInstanceStatus.Waiting, instance.Status);
            Assert.Equal(2, await db.WorkflowTasks.CountAsync());
            var successor = await db.WorkflowTasks.SingleAsync(item =>
                item.Status == WorkflowTaskStatus.Pending
            );
            Assert.Equal("ITApproval", successor.BpmnElementId);
            Assert.Equal(
                _it,
                (
                    await db.Notifications.SingleAsync(item => item.WorkflowTaskId == successor.Id)
                ).UserId
            );
        }
        Assert.Equal(
            1,
            await db.WorkflowHistory.CountAsync(item =>
                item.EventType == WorkflowEventType.TaskCompleted
            )
        );
    }

    [Fact]
    public async Task SqliteWriteLockIsReportedAsRetryableConflict()
    {
        await using var db = OpenContext();
        await using (await db.Database.BeginTransactionAsync())
        {
            var error = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                StartAsync(timeout: 1)
            );
            Assert.Contains(
                Assert.IsType<SqliteException>(error.InnerException).SqliteErrorCode,
                new[] { 5, 6 }
            );
        }

        await AssertNoExecutionAsync();
        await AssertPendingAsync(await StartAsync(), "HRApproval", HrUnit);
    }

    private static User Employee(Guid id, Guid unit, bool active = true) =>
        new()
        {
            Id = id,
            FullName = "Employee",
            Email = $"{id:N}@example.test",
            OrganizationalUnitId = unit,
            IsActive = active,
        };

    private AppDbContext OpenContext(int timeout = 10)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_directory.FullName, "engine.db"),
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = timeout,
        };
        return new(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection.ToString()).Options
        );
    }

    private static WorkflowEngine Engine(AppDbContext db) =>
        new(db, new BpmnParser(new BpmnValidator()));

    private async Task<WorkflowExecutionResult> StartAsync(
        Guid? actor = null,
        Guid? mailId = null,
        Guid? versionId = null,
        int timeout = 10
    )
    {
        await using var db = OpenContext(timeout);
        return await Engine(db)
            .StartAsync(actor ?? _sender, new(mailId ?? _mail, versionId ?? _version));
    }

    private async Task<WorkflowExecutionResult> CompleteAsync(
        WorkflowTask task,
        Guid actor,
        WorkflowTaskOutcome outcome = WorkflowTaskOutcome.Approved,
        string? comment = null,
        Guid? version = null
    )
    {
        await using var db = OpenContext();
        return await Engine(db)
            .CompleteTaskAsync(task.Id, actor, new(outcome, comment, version ?? task.Version));
    }

    private async Task<WorkflowTask> AssertPendingAsync(
        WorkflowExecutionResult result,
        string node,
        Guid unit
    )
    {
        Assert.Equal(WorkflowInstanceStatus.Waiting, result.Status);
        Assert.Equal(node, result.CurrentNodeId);
        await using var db = OpenContext();
        var instance = await db.WorkflowInstances.SingleAsync();
        Assert.Equal(
            (result.InstanceId, WorkflowInstanceStatus.Waiting, node),
            (instance.Id, instance.Status, instance.CurrentNodeId)
        );
        Assert.Null(instance.CompletedAt);
        var pending = await db.WorkflowTasks.SingleAsync(task =>
            task.Status == WorkflowTaskStatus.Pending
        );
        Assert.Equal(result.PendingTaskId, pending.Id);
        Assert.Equal(result.InstanceId, pending.WorkflowInstanceId);
        Assert.Equal(node, pending.BpmnElementId);
        Assert.Equal(unit, pending.AssignedUnitId);
        Assert.Null(pending.AssignedUserId);
        Assert.Null(pending.Outcome);
        return pending;
    }

    private async Task AssertNoExecutionAsync()
    {
        await using var db = OpenContext();
        Assert.False(await db.WorkflowInstances.AnyAsync());
        Assert.False(await db.WorkflowTasks.AnyAsync());
        Assert.False(await db.WorkflowHistory.AnyAsync());
    }

    private async Task AssertRolledBackAsync(WorkflowTask previous, Guid instanceVersion)
    {
        await using var db = OpenContext();
        var task = await db.WorkflowTasks.SingleAsync();
        var instance = await db.WorkflowInstances.SingleAsync();
        Assert.Equal(
            (previous.Id, previous.Version, WorkflowTaskStatus.Pending),
            (task.Id, task.Version, task.Status)
        );
        Assert.Null(task.Outcome);
        Assert.Null(task.CompletedById);
        Assert.Null(task.CompletedAt);
        Assert.Null(task.Comment);
        Assert.Equal(
            (instanceVersion, WorkflowInstanceStatus.Waiting, previous.BpmnElementId),
            (instance.Version, instance.Status, instance.CurrentNodeId)
        );
        Assert.Equal(5, await db.WorkflowHistory.CountAsync());
        Assert.False(
            await db.WorkflowHistory.AnyAsync(entry =>
                entry.EventType == WorkflowEventType.TaskCompleted
            )
        );
    }

    private async Task<WorkflowTask> ReadTaskAsync(Guid id)
    {
        await using var db = OpenContext();
        return await db.WorkflowTasks.SingleAsync(task => task.Id == id);
    }

    private async Task<WorkflowInstance> ReadInstanceAsync()
    {
        await using var db = OpenContext();
        return await db.WorkflowInstances.SingleAsync();
    }

    private async Task UpdateVersionAsync(Action<WorkflowVersion> update)
    {
        await using var db = OpenContext();
        update(
            await db.WorkflowVersions.Include(version => version.WorkflowDefinition).SingleAsync()
        );
        await db.SaveChangesAsync();
    }

    private async Task SetEmployeeAsync(Guid id, Action<User> update)
    {
        await using var db = OpenContext();
        update(await db.Users.SingleAsync(user => user.Id == id));
        await db.SaveChangesAsync();
    }

    private static async Task<Exception?[]> RaceAsync(Func<Task> first, Func<Task> second)
    {
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = new[] { first, second }
            .Select(operation =>
                Task.Run(async () =>
                {
                    if (Interlocked.Increment(ref ready) == 2)
                        start.SetResult();

                    await start.Task;
                    return await Record.ExceptionAsync(operation);
                })
            )
            .ToArray();
        return await Task.WhenAll(attempts);
    }
}

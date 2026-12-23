using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests : IAsyncLifetime
{
    private static readonly Guid HrUnit = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid ItUnit = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid FinanceUnit = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly string ResignationXml = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "resignation-workflow.bpmn")
    );
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("workflow-mail-");
    private readonly Guid _sender = Guid.NewGuid();
    private readonly Guid _hr = Guid.NewGuid();
    private readonly Guid _otherHr = Guid.NewGuid();
    private readonly Guid _inactiveHr = Guid.NewGuid();
    private readonly Guid _it = Guid.NewGuid();
    private readonly Guid _finance = Guid.NewGuid();
    private readonly Guid _unrelated = Guid.NewGuid();
    private readonly Guid _version = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await using var db = OpenContext();
        await db.Database.MigrateAsync();
        var senderUnit = new OrganizationalUnit { Name = "Administration" };
        db.OrganizationalUnits.AddRange(
            senderUnit,
            new OrganizationalUnit { Id = HrUnit, Name = "HR" },
            new OrganizationalUnit { Id = ItUnit, Name = "IT" },
            new OrganizationalUnit { Id = FinanceUnit, Name = "Finance" }
        );
        db.Users.AddRange(
            Employee(_sender, senderUnit.Id),
            Employee(_hr, HrUnit),
            Employee(_otherHr, HrUnit),
            Employee(_inactiveHr, HrUnit, active: false),
            Employee(_it, ItUnit),
            Employee(_finance, FinanceUnit),
            Employee(_unrelated, senderUnit.Id)
        );
        var manager = new Role { Name = "Manager", Code = RoleCodes.Manager };
        db.UserRoles.AddRange(
            new[] { _hr, _otherHr, _it, _finance }.Select(id => new UserRole
            {
                UserId = id,
                Role = manager,
            })
        );
        var version = NewVersion("Resignation");
        version.Id = _version;
        db.WorkflowVersions.Add(version);
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync()
    {
        _directory.Delete(recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task TemplateListReturnsOnlyActivePublishedCompatibleVersions()
    {
        await using var db = OpenContext();
        var draft = NewVersion("Draft", status: WorkflowVersionStatus.Draft);
        var superseded = NewVersion("Superseded", status: WorkflowVersionStatus.Superseded);
        var disabled = NewVersion("Disabled", active: false);
        var legacy = NewVersion("Incompatible", xml: "<definitions />");
        var another = NewVersion("Business trip");
        db.AddRange(draft, superseded, disabled, legacy, another);
        await db.SaveChangesAsync();

        var templates = await new WorkflowService(
            new WorkflowRepository(db, new WorkflowTaskAccess(db)),
            Parser()
        ).GetPublishedAsync();

        Assert.Collection(
            templates,
            template =>
                Assert.Equal(
                    new(another.WorkflowDefinition.Id, another.Id, "Business trip", null, 1),
                    template
                ),
            template =>
            {
                Assert.Equal("Resignation", template.Name);
                Assert.Equal(_version, template.VersionId);
            }
        );
    }

    [Fact]
    public async Task OrdinaryMailStillUsesRecipientsForMailboxAndStatusChanges()
    {
        await using var db = OpenContext();
        var service = MailService(db);
        await Assert.ThrowsAsync<ValidationException>(() => service.SendAsync(_sender, Message()));
        var id = await service.SendAsync(_sender, Message(to: [_hr], cc: [_it]));

        Assert.Equal(1, await service.GetUnreadCountAsync(_hr));
        var inbox = await service.GetMailboxAsync(
            _hr,
            new() { Folder = MailFolder.Inbox, Search = "Resignation" }
        );
        Assert.Equal(id, Assert.Single(inbox.Items).Id);
        var details = Assert.IsType<MailDetailsDto>(await service.GetByIdAsync(id, _hr));
        Assert.Null(details.Workflow);
        Assert.Equal(2, details.Recipients.Count);
        await service.SetReadStatusAsync(id, _hr, true);
        Assert.Equal(0, await service.GetUnreadCountAsync(_hr));
        await service.ArchiveAsync(id, _hr, MailboxSide.Recipient);
        Assert.Equal(
            id,
            Assert
                .Single(
                    (
                        await service.GetMailboxAsync(_hr, new() { Folder = MailFolder.Archive })
                    ).Items
                )
                .Id
        );
        await service.RestoreAsync(id, _hr, MailboxSide.Recipient);
        Assert.Equal(
            id,
            Assert
                .Single(
                    (await service.GetMailboxAsync(_hr, new() { Folder = MailFolder.Inbox })).Items
                )
                .Id
        );
        Assert.False(await db.WorkflowInstances.AnyAsync());
    }

    [Fact]
    public async Task WorkflowSendCommitsMailInstanceTaskAndHistoryWithoutRecipients()
    {
        var id = await SendAsync(Message(_version));

        await AssertSubmittedAsync(id);
    }

    [Fact]
    public async Task WorkflowSelectionMustExistAndForbidsManualToOrCc()
    {
        foreach (
            var message in new[]
            {
                Message(Guid.Empty),
                Message(Guid.NewGuid()),
                Message(_version, to: [_hr]),
                Message(_version, cc: [_it]),
            }
        )
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(message));
            await Assert.ThrowsAsync<ValidationException>(() => CreateDraftAsync(message));
        }

        await AssertNoRuntimeAsync();
        await using var db = OpenContext();
        Assert.False(await db.Mails.AnyAsync());
    }

    [Fact]
    public async Task DraftModeChangesSynchronizeRecipientsAndPreserveTheSubmittedMailId()
    {
        var id = await CreateDraftAsync(Message(to: [_hr], cc: [_it]));
        await UpdateDraftAsync(id, Message(_version));
        await using (var db = OpenContext())
        {
            var draft = Assert.IsType<MailDetailsDto>(
                await MailService(db).GetByIdAsync(id, _sender)
            );
            Assert.Equal(_version, draft.SelectedWorkflowVersionId);
            Assert.Empty(draft.Recipients);
            Assert.Null(draft.Workflow);
        }

        await UpdateDraftAsync(id, Message(to: [_finance]));
        var ordinary = await ReadMailAsync(id);
        Assert.Null(ordinary.SelectedWorkflowVersionId);
        Assert.Equal(_finance, Assert.Single(ordinary.Recipients).UserId);
        await UpdateDraftAsync(id, Message(_version));
        await SendDraftAsync(id, Message(_version));

        await AssertSubmittedAsync(id);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("superseded")]
    [InlineData("incompatible")]
    [InlineData("unassigned")]
    public async Task FailedWorkflowSubmissionLeavesNoNewMailAndPreservesExistingDraft(
        string failure
    )
    {
        var id = await CreateDraftAsync(Message(_version));
        var original = await ReadMailAsync(id);
        await using (var db = OpenContext())
        {
            var version = await db
                .WorkflowVersions.Include(item => item.WorkflowDefinition)
                .SingleAsync();
            switch (failure)
            {
                case "disabled":
                    version.WorkflowDefinition.IsActive = false;
                    break;
                case "superseded":
                    version.Status = WorkflowVersionStatus.Superseded;
                    break;
                case "incompatible":
                    version.BpmnXml = "<definitions />";
                    break;
                case "unassigned":
                    foreach (
                        var member in await db
                            .Users.Where(user => user.OrganizationalUnitId == HrUnit)
                            .ToListAsync()
                    )
                        member.IsActive = false;
                    break;
            }
            await db.SaveChangesAsync();
        }

        var edited = Message(_version);
        edited.Subject = "Edited subject";
        edited.Body = "Edited content";
        var directError = await Record.ExceptionAsync(() => SendAsync(edited));
        Assert.IsAssignableFrom<ValidationException>(directError);
        var draftError = await Record.ExceptionAsync(() => SendDraftAsync(id, edited));
        Assert.IsAssignableFrom<ValidationException>(draftError);
        await AssertOriginalDraftAsync(original);
        await AssertNoRuntimeAsync();

        // Saving a draft remains possible even when its selected version is unavailable.
        await UpdateDraftAsync(id, edited);
        var updated = await ReadMailAsync(id);
        Assert.Equal(_version, updated.SelectedWorkflowVersionId);
        Assert.Equal("Edited subject", updated.Subject);
    }

    [Fact]
    public async Task FailedHistoryWriteRestoresOriginalDraftAndFreshScopeCanRetry()
    {
        var id = await CreateDraftAsync(Message(to: [_it]));
        var original = await ReadMailAsync(id);
        await using var db = OpenContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER deny_history BEFORE INSERT ON WorkflowHistory
            BEGIN
                SELECT RAISE(ABORT, 'forced history failure');
            END;
            """
        );

        var submission = Message(_version);
        submission.Title = "Different title";
        submission.Subject = "Different subject";
        submission.Body = "<p>Different body</p>";
        var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
            SendDraftAsync(id, submission)
        );
        Assert.Contains("forced history failure", error.InnerException!.Message);
        await Assert.ThrowsAsync<DbUpdateException>(() => SendAsync(submission));
        await AssertOriginalDraftAsync(original);
        await AssertNoRuntimeAsync();

        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER deny_history;");
        await SendDraftAsync(id, submission);
        await AssertSubmittedAsync(id);
    }

    [Fact]
    public async Task ConcurrentDraftSendsCreateOneWorkflow()
    {
        var id = await CreateDraftAsync(Message(_version));
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable
            .Range(0, 2)
            .Select(_ =>
                Task.Run(async () =>
                {
                    if (Interlocked.Increment(ref ready) == 2)
                        start.SetResult();
                    await start.Task;
                    return await Record.ExceptionAsync(() => SendDraftAsync(id, Message(_version)));
                })
            )
            .ToArray();

        var failures = await Task.WhenAll(attempts);

        Assert.Single(failures, failure => failure is null);
        var failure = Assert.Single(failures, failure => failure is not null);
        Assert.True(
            failure is KeyNotFoundException or DbUpdateConcurrencyException,
            failure!.ToString()
        );
        await AssertSubmittedAsync(id);
    }

    [Fact]
    public async Task CurrentDepartmentAndPriorCompleterAccessFollowsTheHandoff()
    {
        var id = await SendAsync(Message(_version));
        await using var db = OpenContext();
        var mail = MailService(db);
        Assert.NotNull(await mail.GetByIdAsync(id, _sender));
        Assert.NotNull(await mail.GetByIdAsync(id, _hr));
        Assert.NotNull(await mail.GetByIdAsync(id, _otherHr));
        Assert.Null(await mail.GetByIdAsync(id, _it));
        Assert.Null(await mail.GetByIdAsync(id, _unrelated));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            mail.GetByIdAsync(id, _inactiveHr)
        );
        Assert.Empty((await mail.GetMailboxAsync(_hr, new() { Folder = MailFolder.Inbox })).Items);
        Assert.Equal(0, await mail.GetUnreadCountAsync(_hr));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            mail.SetReadStatusAsync(id, _hr, true)
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            mail.ArchiveAsync(id, _hr, MailboxSide.Recipient)
        );
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            mail.ArchiveAsync(id, _hr, MailboxSide.Sender)
        );

        await CompletePendingTaskAsync(_hr);

        Assert.NotNull(await mail.GetByIdAsync(id, _hr));
        Assert.Null(await mail.GetByIdAsync(id, _otherHr));
        Assert.Null(await mail.GetByIdAsync(id, _finance));
        var details = Assert.IsType<MailDetailsDto>(await mail.GetByIdAsync(id, _it));
        Assert.Equal("IT Approval", details.Workflow?.CurrentTaskName);

        await CompletePendingTaskAsync(_it, WorkflowTaskOutcome.Rejected);

        var rejected = Assert.IsType<WorkflowSummaryDto>(
            (await mail.GetByIdAsync(id, _it))?.Workflow
        );
        Assert.Equal(WorkflowInstanceStatus.Rejected, rejected.Status);
        Assert.Null(rejected.CurrentTaskName);
        Assert.NotNull(rejected.CompletedAt);
    }

    [Fact]
    public async Task PendingUserAssignmentGrantsAccessOnlyToThatUser()
    {
        await using (var db = OpenContext())
        {
            var version = await db.WorkflowVersions.SingleAsync();
            version.BpmnXml = version.BpmnXml.Replace(
                $"""assignmentType="department" assignedDepartment="{HrUnit:D}" />""",
                $"""assignmentType="user" assignedUser="{_hr:D}" />"""
            );
            await db.SaveChangesAsync();
        }
        var id = await SendAsync(Message(_version));

        await using var scope = OpenContext();
        var service = MailService(scope);
        Assert.NotNull(await service.GetByIdAsync(id, _hr));
        Assert.Null(await service.GetByIdAsync(id, _otherHr));
    }

    private WorkflowVersion NewVersion(
        string name,
        bool active = true,
        WorkflowVersionStatus status = WorkflowVersionStatus.Published,
        string? xml = null
    ) =>
        new()
        {
            BpmnXml = xml ?? ResignationXml,
            CreatedById = _sender,
            Status = status,
            WorkflowDefinition = new WorkflowDefinition
            {
                Name = name,
                IsActive = active,
                CreatedById = _sender,
            },
        };

    private static User Employee(Guid id, Guid unit, bool active = true) =>
        new()
        {
            Id = id,
            FullName = "Employee",
            Email = $"{id:N}@example.test",
            OrganizationalUnitId = unit,
            IsActive = active,
        };

    private static ComposeMailDto Message(
        Guid? version = null,
        List<Guid>? to = null,
        List<Guid>? cc = null
    ) =>
        new()
        {
            Title = "Application",
            Subject = "Resignation request",
            Body = "<p>Please review.</p>",
            WorkflowVersionId = version,
            To = to ?? [],
            Cc = cc ?? [],
        };

    private AppDbContext OpenContext(Action<string>? commandLog = null)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_directory.FullName, "mail.db"),
            ForeignKeys = true,
            Pooling = false,
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection.ToString());
        if (commandLog is not null)
            options.LogTo(commandLog, [RelationalEventId.CommandExecuted]);
        return new(options.Options);
    }

    private static BpmnParser Parser() => new(new BpmnValidator());

    private static NotificationService Notifications(
        AppDbContext db,
        INotificationPublisher? publisher = null
    ) => new(new NotificationRepository(db, new WorkflowTaskAccess(db)), publisher);

    private static MailService MailService(AppDbContext db) =>
        new(
            new MailRepository(db, new WorkflowTaskAccess(db)),
            new WorkflowEngine(db, Parser()),
            Notifications(db)
        );

    private async Task<Guid> CreateDraftAsync(ComposeMailDto message)
    {
        await using var db = OpenContext();
        return await MailService(db).CreateDraftAsync(_sender, message);
    }

    private async Task UpdateDraftAsync(Guid id, ComposeMailDto message)
    {
        await using var db = OpenContext();
        await MailService(db).UpdateDraftAsync(id, _sender, message);
    }

    private async Task SendDraftAsync(Guid id, ComposeMailDto message)
    {
        await using var db = OpenContext();
        await MailService(db).SendDraftAsync(id, _sender, message);
    }

    private async Task<Guid> SendAsync(ComposeMailDto message)
    {
        await using var db = OpenContext();
        return await MailService(db).SendAsync(_sender, message);
    }

    private async Task<Mail> ReadMailAsync(Guid id)
    {
        await using var db = OpenContext();
        return await db.Mails.Include(mail => mail.Recipients).SingleAsync(mail => mail.Id == id);
    }

    private async Task CompletePendingTaskAsync(
        Guid actor,
        WorkflowTaskOutcome outcome = WorkflowTaskOutcome.Approved,
        string? comment = null
    )
    {
        await using var db = OpenContext();
        var task = await db
            .WorkflowTasks.AsNoTracking()
            .SingleAsync(task => task.Status == WorkflowTaskStatus.Pending);
        await new WorkflowEngine(db, Parser()).CompleteTaskAsync(
            task.Id,
            actor,
            new(outcome, comment, task.Version)
        );
    }

    private async Task AssertNoRuntimeAsync()
    {
        await using var db = OpenContext();
        Assert.False(await db.WorkflowInstances.AnyAsync());
        Assert.False(await db.WorkflowTasks.AnyAsync());
        Assert.False(await db.WorkflowHistory.AnyAsync());
    }

    private async Task AssertOriginalDraftAsync(Mail original)
    {
        await using var db = OpenContext();
        var restored = await db.Mails.Include(mail => mail.Recipients).SingleAsync();
        Assert.Equal(MailStatus.Draft, restored.Status);
        Assert.Null(restored.SentAt);
        Assert.Equal(
            (original.Id, original.Version, original.SelectedWorkflowVersionId),
            (restored.Id, restored.Version, restored.SelectedWorkflowVersionId)
        );
        Assert.Equal(
            (original.Title, original.Subject, original.Body),
            (restored.Title, restored.Subject, restored.Body)
        );
        Assert.Equal(
            original.Recipients.Select(recipient =>
                (recipient.Id, recipient.UserId, recipient.Type)
            ),
            restored.Recipients.Select(recipient =>
                (recipient.Id, recipient.UserId, recipient.Type)
            )
        );
    }

    private async Task AssertSubmittedAsync(Guid id)
    {
        await using var db = OpenContext();
        var mail = await db.Mails.Include(item => item.Recipients).SingleAsync();
        Assert.Equal(
            (id, MailStatus.Sent, (Guid?)_version),
            (mail.Id, mail.Status, mail.SelectedWorkflowVersionId)
        );
        Assert.NotNull(mail.SentAt);
        Assert.Empty(mail.Recipients);
        var instance = await db.WorkflowInstances.SingleAsync();
        Assert.Equal(
            (id, _version, WorkflowInstanceStatus.Waiting),
            (instance.MailId, instance.WorkflowVersionId, instance.Status)
        );
        var task = await db.WorkflowTasks.SingleAsync();
        Assert.Equal(
            (instance.Id, "HRApproval", (Guid?)HrUnit),
            (task.WorkflowInstanceId, task.BpmnElementId, task.AssignedUnitId)
        );
        Assert.Equal(WorkflowTaskStatus.Pending, task.Status);
        Assert.Equal(
            5,
            await db.WorkflowHistory.CountAsync(entry => entry.WorkflowInstanceId == instance.Id)
        );
        var service = MailService(db);
        var details = Assert.IsType<MailDetailsDto>(await service.GetByIdAsync(id, _sender));
        var workflow = Assert.IsType<WorkflowSummaryDto>(details.Workflow);
        Assert.Equal(
            (instance.Id, "Resignation", 1, "HR Approval"),
            (
                workflow.InstanceId,
                workflow.WorkflowName,
                workflow.VersionNumber,
                workflow.CurrentTaskName
            )
        );
        Assert.Equal(
            id,
            Assert
                .Single(
                    (
                        await service.GetMailboxAsync(_sender, new() { Folder = MailFolder.Sent })
                    ).Items
                )
                .Id
        );
    }
}

using System.Text.Json;
using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Fact]
    public async Task ResignationFromPublishedDesignerExportThroughDelegatedHrAndSharedRoles()
    {
        var engineer = new Role
        {
            Id = Guid.Parse("00000000-0000-0000-0001-000000000002"),
            Code = "ENGINEER",
            Name = "Engineer",
        };
        var accountant = new Role
        {
            Id = Guid.Parse("00000000-0000-0000-0001-000000000003"),
            Code = "ACCOUNTANT",
            Name = "Accountant",
        };
        var sara = Employee(Guid.NewGuid(), HrUnit);
        var omar = Employee(Guid.NewGuid(), ItUnit);
        var khalid = Employee(Guid.NewGuid(), FinanceUnit);
        var mustafa = Employee(Guid.NewGuid(), FinanceUnit, active: false);
        sara.FullName = "Sara";
        omar.FullName = "Omar";
        khalid.FullName = "Khalid";
        mustafa.FullName = "Mustafa";
        await using var db = OpenContext();
        db.Users.AddRange(sara, omar, khalid, mustafa);
        db.UserRoles.Add(
            new UserRole
            {
                User = sara,
                Role = new Role { Code = RoleCodes.Secretary, Name = "Secretary" },
            }
        );
        db.UserRoles.AddRange(
            new UserRole { UserId = _it, Role = engineer },
            new UserRole { User = omar, Role = engineer },
            new UserRole { UserId = _finance, Role = accountant },
            new UserRole { User = khalid, Role = accountant },
            new UserRole { User = mustafa, Role = accountant }
        );
        await db.SaveChangesAsync();

        var xml = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "resignation-role-workflow.bpmn")
        );
        var workflows = new WorkflowService(
            new WorkflowRepository(db, new WorkflowTaskAccess(db)),
            Parser()
        );
        var definition = await workflows.CreateAsync(
            _sender,
            new("Resignation with clearance", null, xml)
        );
        var draftVersion = await db
            .WorkflowVersions.AsNoTracking()
            .SingleAsync(version => version.WorkflowDefinitionId == definition);
        Assert.True((await workflows.PublishAsync(draftVersion.Id, draftVersion.Version)).IsValid);
        Assert.Contains(await workflows.GetPublishedAsync(), template =>
            template.VersionId == draftVersion.Id
        );

        var draft = await CreateDraftAsync(Message(draftVersion.Id));
        var attachments = Attachments(db, StorageOptions());
        var letter = await attachments.UploadAsync(
            draft,
            _sender,
            "resignation.txt",
            Text("Resignation letter")
        );
        await SendDraftAsync(draft, Message(draftVersion.Id));
        var sent = await ReadMailAsync(draft);
        var queries = TaskService(db);
        var hr = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        Assert.True(hr.CanComplete);
        Assert.True(
            Assert
                .Single(
                    (
                        await queries.GetPendingTasksAsync(
                            sara.Id,
                            filter: WorkflowTaskFilter.Assistance
                        )
                    ).Items
                )
                .IsAssistanceOnly
        );
        Assert.Equal(0, await queries.GetPendingCountAsync(sara.Id));
        await AssertAssignmentRecipients(hr.Id, _hr, _otherHr);

        Assert.Equal(
            sara.Id,
            Assert.Single(await queries.GetDelegationCandidatesAsync(hr.Id, _hr, sara.Email)).Id
        );
        var hrVersion = (await queries.GetTaskAsync(hr.Id, _hr))!.Version;
        await DelegateAsync(hr.Id, _hr, new(sara.Id, "Internal personnel note", hrVersion));
        await AssertRuntimeIntegrityAsync();
        Assert.Empty(
            (await queries.GetPendingTasksAsync(_hr, filter: WorkflowTaskFilter.Actionable)).Items
        );
        Assert.Equal(
            hr.Id,
            Assert
                .Single(
                    (
                        await queries.GetPendingTasksAsync(
                            _hr,
                            filter: WorkflowTaskFilter.DelegatedByMe
                        )
                    ).Items
                )
                .Id
        );
        var incoming = Assert.Single(
            (
                await queries.GetPendingTasksAsync(
                    sara.Id,
                    filter: WorkflowTaskFilter.DelegatedToMe
                )
            ).Items
        );
        Assert.True(incoming.IsDelegated && incoming.CanComplete && incoming.CanAssist);
        Assert.Equal("Sara", incoming.DelegatedToName);
        Assert.Empty(
            (
                await queries.GetPendingTasksAsync(
                    _otherHr,
                    filter: WorkflowTaskFilter.DelegatedByMe
                )
            ).Items
        );
        Assert.Null((await queries.GetTaskAsync(hr.Id, _otherHr))!.ActiveDelegation!.Reason);
        await AssertAttachmentReadAsync(
            attachments,
            letter.Id,
            sara.Id,
            "resignation.txt",
            "Resignation letter"
        );
        var active = (await queries.GetTaskAsync(hr.Id, sara.Id))!;
        Assert.Equal("Internal personnel note", active.ActiveDelegation!.Reason);
        Assert.True(
            (await Notifications(db).GetAsync(sara.Id))
                .Items.Single(item => item.Type == NotificationType.WorkflowTaskDelegated)
                .CanOpenTask
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DecideAsync(hr.Id, _hr, new(WorkflowTaskOutcome.Approved, null, active.Version))
        );

        var itResult = await DecideAsync(
            hr.Id,
            sara.Id,
            new(WorkflowTaskOutcome.Approved, null, active.Version)
        );
        Assert.Equal("ITApproval", itResult.CurrentNodeId);
        var it = Assert.Single(
            (
                await queries.GetPendingTasksAsync(omar.Id, filter: WorkflowTaskFilter.Actionable)
            ).Items
        );
        Assert.Equal(it.Id, Assert.Single((await queries.GetPendingTasksAsync(_it)).Items).Id);
        await AssertAssignmentRecipients(it.Id, _it, omar.Id);
        await AssertAttachmentReadAsync(
            attachments,
            letter.Id,
            omar.Id,
            "resignation.txt",
            "Resignation letter"
        );
        var itVersion = (await queries.GetTaskAsync(it.Id, omar.Id))!.Version;
        var financeResult = await DecideAsync(
            it.Id,
            omar.Id,
            new(WorkflowTaskOutcome.Approved, null, itVersion)
        );
        Assert.Equal("FinanceApproval", financeResult.CurrentNodeId);
        var finance = Assert.Single((await queries.GetPendingTasksAsync(khalid.Id)).Items);
        await AssertAssignmentRecipients(finance.Id, _finance, khalid.Id);
        Assert.Null(await MailService(db).GetByIdAsync(draft, _hr));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DecideAsync(finance.Id, mustafa.Id, new(WorkflowTaskOutcome.Approved, null, Guid.Empty))
        );
        var financeVersion = (await queries.GetTaskAsync(finance.Id, _finance))!.Version;
        var final = await DecideAsync(
            finance.Id,
            _finance,
            new(WorkflowTaskOutcome.Approved, null, financeVersion)
        );
        Assert.Equal(
            (WorkflowInstanceStatus.Completed, "ApprovedEnd"),
            (final.Status, final.CurrentNodeId)
        );

        await AssertRuntimeIntegrityAsync();
        await using var verify = OpenContext();
        var instance = await verify.WorkflowInstances.SingleAsync();
        Assert.Equal(draftVersion.Id, instance.WorkflowVersionId);
        var completed = await verify
            .WorkflowTasks.Where(task => task.Status == WorkflowTaskStatus.Completed)
            .ToDictionaryAsync(task => task.BpmnElementId, task => task.CompletedById);
        Assert.Equal(3, completed.Count);
        Assert.Equal(sara.Id, completed["HRApproval"]);
        Assert.Equal(omar.Id, completed["ITApproval"]);
        Assert.Equal(_finance, completed["FinanceApproval"]);
        var delegation = await verify.WorkflowTaskDelegations.SingleAsync();
        Assert.Equal((_hr, sara.Id), (delegation.DelegatedById, delegation.DelegatedToId));
        Assert.NotNull(delegation.EndedAt);
        var saved = await ReadMailAsync(draft);
        Assert.Equal(
            (sent.Version, sent.Subject, sent.Body),
            (saved.Version, saved.Subject, saved.Body)
        );
        await AssertAttachmentReadAsync(
            attachments,
            letter.Id,
            sara.Id,
            "resignation.txt",
            "Resignation letter"
        );
        var senderNotices = await Notifications(verify).GetAsync(_sender);
        Assert.Single(senderNotices.Items, item => item.Type == NotificationType.WorkflowCompleted);
        var delegatorNotice = Assert.Single(
            (await Notifications(verify).GetAsync(_hr)).Items,
            item => item.Type == NotificationType.DelegatedTaskCompleted
        );
        Assert.False(delegatorNotice.CanOpenTask || delegatorNotice.CanOpenMail);
        var tracking = Assert.IsType<WorkflowRequesterTrackingDto>(
            await queries.GetRequesterTrackingAsync(instance.Id, _sender)
        );
        Assert.Equal(
            "Sara",
            Assert
                .Single(tracking.Activity, entry => entry.Type == WorkflowEventType.TaskDelegated)
                .Delegation!.DelegatedToName
        );
        Assert.Equal(
            "Sara",
            Assert
                .Single(tracking.Activity, entry =>
                    entry.Type == WorkflowEventType.TaskCompleted && entry.Delegation is not null
                )
                .Delegation!.DelegatedToName
        );
        Assert.DoesNotContain("Internal personnel note", JsonSerializer.Serialize(tracking));
        var audit = (await queries.GetAuditAsync(instance.Id, _hr))!;
        Assert.Equal(
            new[] { "HRApproval", "ITApproval", "FinanceApproval" },
            audit.CompletedTaskNodeIds
        );
        Assert.DoesNotContain("Internal personnel note", JsonSerializer.Serialize(audit));
        return;

        async Task AssertAssignmentRecipients(Guid taskId, params Guid[] expected)
        {
            var actual = await db
                .Notifications.Where(item =>
                    item.WorkflowTaskId == taskId
                    && item.Type == NotificationType.WorkflowTaskAssigned
                )
                .Select(item => item.UserId)
                .ToArrayAsync();
            Assert.Equal(expected.Order(), actual.Order());
        }
    }

    [Fact]
    public async Task NotificationTransportFailureLeavesCommittedDelegationAvailableForOfflineRefresh()
    {
        var colleague = await AddDelegationColleagueAsync();
        await SendAsync(Message(_version));
        var original = await ReadDelegationTaskAsync();
        var attempts = 0;
        var publisher = new DelegationPublisher(_ =>
        {
            attempts++;
            throw new IOException("Simulated delivery failure.");
        });
        await using (var write = OpenContext())
            await new WorkflowEngine(
                write,
                Parser(),
                Notifications(write, publisher)
            ).DelegateTaskAsync(original.Id, _hr, new(colleague, null, original.Version));

        Assert.Equal(1, attempts);
        await using var verify = OpenContext();
        var notice = Assert.Single(
            (await Notifications(verify).GetAsync(colleague, unreadOnly: true)).Items
        );
        Assert.True(notice.CanOpenTask);
        Assert.Equal(NotificationType.WorkflowTaskDelegated, notice.Type);
        Assert.True(await new WorkflowTaskAccess(verify).CanCompleteAsync(original.Id, colleague));
        await AssertRuntimeIntegrityAsync();
    }

    [Fact]
    public async Task DelegatedCompletionNoticeLinksOnlyToIndependentlyReadableCorrespondence()
    {
        await using var db = OpenContext();
        var version = NewVersion("Self review", xml: BpmnTestDiagrams.Sequential(_sender));
        db.WorkflowVersions.Add(version);
        await db.SaveChangesAsync();
        var mailId = await SendAsync(Message(version.Id));
        var task = await ReadDelegationTaskAsync();
        await DelegateAsync(task.Id, _sender, new(_unrelated, null, task.Version));
        var active = await ReadDelegationTaskAsync();
        await DecideAsync(
            task.Id,
            _unrelated,
            new(WorkflowTaskOutcome.Approved, null, active.Version)
        );

        var notice = Assert.Single((await Notifications(db).GetAsync(_sender)).Items, item =>
            item.Type == NotificationType.DelegatedTaskCompleted
        );
        Assert.Equal(mailId, notice.MailId);
        Assert.False(notice.CanOpenTask);
        Assert.True(notice.CanOpenMail);
        Assert.NotNull(await MailService(db).GetByIdAsync(mailId, _sender));
        Assert.Null(await TaskService(db).GetTaskAsync(task.Id, _sender));
    }

    private async Task AssertRuntimeIntegrityAsync()
    {
        await using var verify = OpenContext();
        Assert.False(
            await verify.WorkflowInstances.AnyAsync(instance =>
                instance.Status == WorkflowInstanceStatus.Waiting
                    && (
                        instance.Tasks.Count(task => task.Status == WorkflowTaskStatus.Pending) != 1
                        || !instance.Tasks.Any(task =>
                            task.Status == WorkflowTaskStatus.Pending
                            && task.BpmnElementId == instance.CurrentNodeId
                        )
                    )
                || (
                    instance.Status == WorkflowInstanceStatus.Completed
                    || instance.Status == WorkflowInstanceStatus.Rejected
                ) && instance.Tasks.Any(task => task.Status == WorkflowTaskStatus.Pending)
            )
        );
        Assert.False(
            await verify.WorkflowTasks.AnyAsync(task =>
                task.Status == WorkflowTaskStatus.Completed && task.CompletedById == null
                || task.DelegatedToUserId != null
                    && (
                        task.Status != WorkflowTaskStatus.Pending
                        || !task.Delegations.Any(record =>
                            record.EndedAt == null && record.DelegatedToId == task.DelegatedToUserId
                        )
                    )
            )
        );
        Assert.False(
            await verify.WorkflowTaskDelegations.AnyAsync(record =>
                record.EndedAt == null
                    && (
                        record.WorkflowTask.Status != WorkflowTaskStatus.Pending
                        || record.WorkflowTask.DelegatedToUserId != record.DelegatedToId
                    )
                || record.RevokedAt != null && record.EndedAt != record.RevokedAt
            )
        );
    }
}

using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Theory]
    [InlineData(WorkflowTaskOutcome.Approved, "ITApproval")]
    [InlineData(WorkflowTaskOutcome.Rejected, "RejectedEnd")]
    public async Task DelegatedSecretaryDecidesOriginalTaskAndKeepsCompletedCorrespondenceAccess(
        WorkflowTaskOutcome outcome,
        string nextNode
    )
    {
        var delegateId = await AddDelegationColleagueAsync(secretary: true);
        await using var read = OpenContext();
        var mailId = await CreateDraftAsync(Message(_version));
        var attachments = Attachments(read, StorageOptions());
        var attachment = await attachments.UploadAsync(
            mailId,
            _sender,
            "request.txt",
            Text("request")
        );
        await SendDraftAsync(mailId, Message(_version));
        var before = await read.WorkflowTasks.AsNoTracking().SingleAsync();
        var instance = await read.WorkflowInstances.AsNoTracking().SingleAsync();
        var queries = TaskService(read);
        Assert.False((await queries.GetTaskAsync(before.Id, delegateId))!.CanDelegate);

        var refreshes = new List<Guid[]>();
        var publisher = new DelegationPublisher(async recipients =>
        {
            await using var verify = OpenContext();
            Assert.True(
                await verify.Notifications.AnyAsync(notification =>
                    notification.Type == NotificationType.WorkflowTaskDelegated
                    && notification.UserId == delegateId
                )
            );
            refreshes.Add(recipients);
        });
        await using (var write = OpenContext())
        {
            await new WorkflowEngine(
                write,
                Parser(),
                Notifications(write, publisher)
            ).DelegateTaskAsync(
                before.Id,
                _hr,
                new(delegateId, "  Cover this request  ", before.Version)
            );
        }

        Assert.Equal(new[] { _hr, _otherHr, delegateId }.Order(), Assert.Single(refreshes).Order());
        var pending = await read.WorkflowTasks.AsNoTracking().SingleAsync();
        var sameInstance = await read.WorkflowInstances.AsNoTracking().SingleAsync();
        Assert.Equal(
            (
                before.Id,
                before.AssignedUnitId,
                before.AssignedRoleId,
                before.AssignedUserId,
                before.Status
            ),
            (
                pending.Id,
                pending.AssignedUnitId,
                pending.AssignedRoleId,
                pending.AssignedUserId,
                pending.Status
            )
        );
        Assert.Equal(
            (instance.Version, instance.CurrentNodeId, instance.Status),
            (sameInstance.Version, sameInstance.CurrentNodeId, sameInstance.Status)
        );
        Assert.Equal(delegateId, pending.DelegatedToUserId);
        Assert.NotEqual(before.Version, pending.Version);
        Assert.Null(pending.CompletedById);
        Assert.Null(pending.Outcome);

        var delegated = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(pending.Id, delegateId)
        );
        var history = Assert.Single(delegated.DelegationHistory);
        Assert.Equal(history, delegated.ActiveDelegation);
        Assert.Equal(
            (_hr, delegateId, "Cover this request"),
            (history.DelegatedById, history.DelegatedToId, history.Reason)
        );
        Assert.True(delegated.CanComplete);
        Assert.False(delegated.CanDelegate);
        Assert.False(delegated.CanRevokeDelegation);
        Assert.Equal(1, await queries.GetPendingCountAsync(delegateId));
        Assert.Equal(0, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(0, await queries.GetPendingCountAsync(_otherHr));
        Assert.Equal(0, (await new SidebarQuery(read).GetAsync(_hr, true)).PendingCount);
        Assert.True((await queries.GetTaskAsync(pending.Id, _hr))!.CanRevokeDelegation);
        Assert.False((await queries.GetTaskAsync(pending.Id, _otherHr))!.CanComplete);
        Assert.Single((await queries.GetPendingTasksAsync(_otherHr)).Items);
        Assert.NotNull(await MailService(read).GetByIdAsync(mailId, _otherHr));
        Assert.Null(await MailService(read).GetByIdAsync(mailId, _unrelated));
        await AssertAttachmentReadAsync(
            attachments,
            attachment.Id,
            delegateId,
            "request.txt",
            "request"
        );

        var decision = new CompleteWorkflowTaskDto(outcome, null, pending.Version);
        foreach (var original in new[] { _hr, _otherHr })
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                DecideAsync(pending.Id, original, decision)
            );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DelegateAsync(pending.Id, delegateId, new(_otherHr, null, pending.Version))
        );

        var execution = await DecideAsync(pending.Id, delegateId, decision);
        Assert.Equal(nextNode, execution.CurrentNodeId);
        var completed = await read
            .WorkflowTasks.AsNoTracking()
            .SingleAsync(task => task.Id == pending.Id);
        Assert.Equal(delegateId, completed.CompletedById);
        Assert.Equal(outcome, completed.Outcome);
        Assert.Null(completed.DelegatedToUserId);
        var record = await read.WorkflowTaskDelegations.AsNoTracking().SingleAsync();
        Assert.Equal(completed.CompletedAt, record.EndedAt);
        Assert.Null(record.RevokedAt);
        var events = await read
            .WorkflowHistory.Where(item => item.WorkflowTaskId == completed.Id)
            .ToListAsync();
        Assert.Equal(
            _hr,
            Assert
                .Single(events, item => item.EventType == WorkflowEventType.TaskDelegated)
                .PerformedById
        );
        Assert.Equal(
            delegateId,
            Assert
                .Single(events, item => item.EventType == WorkflowEventType.TaskCompleted)
                .PerformedById
        );
        var receipt = await read.Notifications.SingleAsync(item =>
            item.Type == NotificationType.DelegatedTaskCompleted
        );
        Assert.Equal(
            (_hr, (Guid?)delegateId, (Guid?)completed.Id),
            (receipt.UserId, receipt.ActorId, receipt.WorkflowTaskId)
        );
        await AssertAttachmentReadAsync(
            attachments,
            attachment.Id,
            delegateId,
            "request.txt",
            "request"
        );
        Assert.Null((await queries.GetTaskAsync(completed.Id, delegateId))!.ActiveDelegation);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            DecideAsync(completed.Id, delegateId, decision)
        );
    }

    [Fact]
    public async Task RevocationRestoresOriginalAuthorityAndPermitsASecondDelegation()
    {
        var colleague = await AddDelegationColleagueAsync();
        var mailId = await SendAsync(Message(_version));
        var task = await ReadDelegationTaskAsync();
        await DelegateAsync(task.Id, _hr, new(colleague, "First delegation", task.Version));
        var pending = await ReadDelegationTaskAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            RevokeAsync(task.Id, _otherHr, pending.Version)
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            RevokeAsync(task.Id, colleague, pending.Version)
        );
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            RevokeAsync(task.Id, _hr, task.Version)
        );
        await RevokeAsync(task.Id, _hr, pending.Version);

        await using var db = OpenContext();
        var record = await db.WorkflowTaskDelegations.AsNoTracking().SingleAsync();
        Assert.NotNull(record.RevokedAt);
        Assert.Equal(record.EndedAt, record.RevokedAt);
        Assert.Null(await MailService(db).GetByIdAsync(mailId, colleague));
        Assert.Null(await TaskService(db).GetTaskAsync(task.Id, colleague));
        Assert.Equal(
            colleague,
            (
                await db.Notifications.SingleAsync(item =>
                    item.Type == NotificationType.WorkflowTaskDelegationRevoked
                )
            ).UserId
        );
        Assert.True(await new WorkflowTaskAccess(db).CanCompleteAsync(task.Id, _otherHr));

        var restored = await ReadDelegationTaskAsync();
        Assert.Null(restored.DelegatedToUserId);
        Assert.NotEqual(pending.Version, restored.Version);
        await DelegateAsync(task.Id, _otherHr, new(colleague, null, restored.Version));
        Assert.Equal(2, await db.WorkflowTaskDelegations.CountAsync());
        Assert.Equal(
            _otherHr,
            (
                await db.WorkflowTaskDelegations.SingleAsync(item => item.EndedAt == null)
            ).DelegatedById
        );
        await RevokeAsync(task.Id, _otherHr, (await ReadDelegationTaskAsync()).Version);
        var late = await ReadDelegationTaskAsync();
        var approved = await DecideAsync(
            task.Id,
            _hr,
            new(WorkflowTaskOutcome.Approved, null, late.Version)
        );
        Assert.Equal("ITApproval", approved.CurrentNodeId);
        await AssertRuntimeIntegrityAsync();
    }

    [Theory]
    [InlineData("self")]
    [InlineData("outside department")]
    [InlineData("inactive")]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("long reason")]
    public async Task InvalidDelegationsLeaveTaskAndHistoryUnchanged(string invalid)
    {
        await SendAsync(Message(_version));
        var task = await ReadDelegationTaskAsync();
        var delegateId = invalid switch
        {
            "self" => _hr,
            "outside department" => _it,
            "inactive" => _inactiveHr,
            "missing" => Guid.NewGuid(),
            "empty" => Guid.Empty,
            _ => _otherHr,
        };
        var reason = invalid == "long reason" ? new string('x', 2001) : null;

        await Assert.ThrowsAsync<ValidationException>(() =>
            DelegateAsync(task.Id, _hr, new(delegateId, reason, task.Version))
        );

        await using var db = OpenContext();
        Assert.Equal(task.Version, (await ReadDelegationTaskAsync()).Version);
        Assert.Empty(await db.WorkflowTaskDelegations.ToListAsync());
        Assert.False(
            await db.WorkflowHistory.AnyAsync(item =>
                item.EventType == WorkflowEventType.TaskDelegated
            )
        );
        Assert.False(
            await db.Notifications.AnyAsync(item =>
                item.Type == NotificationType.WorkflowTaskDelegated
            )
        );
    }

    [Fact]
    public async Task CandidateSearchUsesTheActiveActorsDepartmentAndExcludesSelfBeforeTheLimit()
    {
        await SendAsync(Message(_version));
        var task = await ReadDelegationTaskAsync();
        var secretary = await AddDelegationColleagueAsync(secretary: true);
        await using var db = OpenContext();
        var actor = await db.Users.SingleAsync(user => user.Id == _hr);
        actor.FullName = "Aardvark";
        var staff = Enumerable
            .Range(0, 23)
            .Select(index => Employee(Guid.NewGuid(), HrUnit))
            .ToArray();
        foreach (var (employee, index) in staff.Select((employee, index) => (employee, index)))
            employee.FullName = $"Delegate {index:D2}";
        db.Users.AddRange(staff);
        await db.SaveChangesAsync();

        var queries = TaskService(db);
        var candidates = await queries.GetDelegationCandidatesAsync(task.Id, _hr, null);
        Assert.Equal(20, candidates.Count);
        Assert.All(candidates, candidate => Assert.Equal(HrUnit, candidate.OrganizationalUnitId));
        Assert.DoesNotContain(candidates, candidate =>
            candidate.Id == _hr || candidate.Id == _inactiveHr
        );
        Assert.Equal(
            staff[^1].Id,
            Assert
                .Single(await queries.GetDelegationCandidatesAsync(task.Id, _hr, " Delegate 22 "))
                .Id
        );
        Assert.Equal(
            staff[^1].Id,
            Assert
                .Single(await queries.GetDelegationCandidatesAsync(task.Id, _hr, staff[^1].Email))
                .Id
        );
        foreach (var employee in new[] { _unrelated, secretary })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                queries.GetDelegationCandidatesAsync(task.Id, employee, null)
            );
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                DelegateAsync(task.Id, employee, new(_otherHr, null, task.Version))
            );
        }

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            DelegateAsync(task.Id, _hr, new(_otherHr, null, Guid.NewGuid()))
        );
        await DelegateAsync(task.Id, _hr, new(staff[0].Id, null, task.Version));
        var delegated = await ReadDelegationTaskAsync();
        await Assert.ThrowsAsync<ValidationException>(() =>
            DelegateAsync(task.Id, _otherHr, new(staff[1].Id, null, delegated.Version))
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            queries.GetDelegationCandidatesAsync(task.Id, _otherHr, null)
        );
        await DecideAsync(
            task.Id,
            staff[0].Id,
            new(WorkflowTaskOutcome.Approved, null, delegated.Version)
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DelegateAsync(task.Id, _hr, new(staff[1].Id, null, delegated.Version))
        );
    }

    [Theory]
    [InlineData("delegate transfer")]
    [InlineData("delegator transfer")]
    [InlineData("delegate inactive")]
    [InlineData("delegator inactive")]
    public async Task ChangedDirectoryInvalidatesDelegatedAuthorityWithoutGivingItBackToOtherAssignees(
        string change
    )
    {
        var colleague = await AddDelegationColleagueAsync();
        await SendAsync(Message(_version));
        var task = await ReadDelegationTaskAsync();
        await DelegateAsync(task.Id, _hr, new(colleague, null, task.Version));
        var pending = await ReadDelegationTaskAsync();

        await using var db = OpenContext();
        var target = change.StartsWith("delegate ") ? colleague : _hr;
        var employee = await db.Users.SingleAsync(user => user.Id == target);
        if (change.EndsWith("inactive"))
            employee.IsActive = false;
        else
            employee.OrganizationalUnitId = ItUnit;
        await db.SaveChangesAsync();

        var decision = new CompleteWorkflowTaskDto(
            WorkflowTaskOutcome.Approved,
            null,
            pending.Version
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DecideAsync(task.Id, colleague, decision)
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            DecideAsync(task.Id, _otherHr, decision)
        );
        Assert.False(await new WorkflowTaskAccess(db).CanCompleteAsync(task.Id, colleague));
        Assert.NotNull((await TaskService(db).GetTaskAsync(task.Id, _otherHr))!.ActiveDelegation);
        Assert.Equal(0, await TaskService(db).GetPendingCountAsync(_otherHr));
        if (target == _hr)
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                RevokeAsync(task.Id, _hr, pending.Version)
            );
        else
            await RevokeAsync(task.Id, _hr, pending.Version);
    }

    [Fact]
    public async Task SpecificRoleAssigneeCanDelegateACompletionOnlyTaskToAnOrdinaryColleague()
    {
        var colleague = await AddDelegationColleagueAsync();
        await using var db = OpenContext();
        var role = new Role { Name = "Auditor", Code = "AUDITOR" };
        var version = NewVersion("Role task", xml: RoleReviewXml(role.Id, _hr));
        db.WorkflowVersions.Add(version);
        db.UserRoles.Add(new UserRole { UserId = _hr, Role = role });
        await db.SaveChangesAsync();
        await SendAsync(Message(version.Id));
        var task = await ReadDelegationTaskAsync();
        await DelegateAsync(task.Id, _hr, new(colleague, null, task.Version));
        var pending = await ReadDelegationTaskAsync();
        Assert.Equal(
            ((Guid?)_hr, (Guid?)HrUnit, (Guid?)role.Id),
            (pending.AssignedUserId, pending.AssignedUnitId, pending.AssignedRoleId)
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            DecideAsync(
                task.Id,
                colleague,
                new(WorkflowTaskOutcome.Rejected, null, pending.Version)
            )
        );
        var result = await DecideAsync(
            task.Id,
            colleague,
            new(WorkflowTaskOutcome.Approved, null, pending.Version)
        );
        Assert.Equal(WorkflowInstanceStatus.Completed, result.Status);
    }

    [Fact]
    public async Task DelegationAndSuccessorFailuresRollbackAuthorityHistoryAndNotifications()
    {
        var colleague = await AddDelegationColleagueAsync();
        await SendAsync(Message(_version));
        var task = await ReadDelegationTaskAsync();
        await using var db = OpenContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER fail_delegation_history BEFORE INSERT ON WorkflowHistory
            WHEN NEW.EventType = 10 BEGIN SELECT RAISE(ABORT, 'test failure'); END;
            """
        );
        var published = false;
        var publisher = new DelegationPublisher(_ =>
        {
            published = true;
            return Task.CompletedTask;
        });
        await using (var write = OpenContext())
        {
            var engine = new WorkflowEngine(write, Parser(), Notifications(write, publisher));
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                engine.DelegateTaskAsync(task.Id, _hr, new(colleague, null, task.Version))
            );
        }
        Assert.False(published);
        Assert.Empty(await db.WorkflowTaskDelegations.ToListAsync());
        Assert.False(
            await db.Notifications.AnyAsync(item =>
                item.Type == NotificationType.WorkflowTaskDelegated
            )
        );
        Assert.Equal(task.Version, (await ReadDelegationTaskAsync()).Version);
        Assert.Null((await ReadDelegationTaskAsync()).DelegatedToUserId);

        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_delegation_history;");
        await DelegateAsync(task.Id, _hr, new(colleague, null, task.Version));
        var pending = await ReadDelegationTaskAsync();
        var nextApprover = await db.Users.SingleAsync(employee => employee.Id == _it);
        nextApprover.IsActive = false;
        await db.SaveChangesAsync();
        var decision = new CompleteWorkflowTaskDto(
            WorkflowTaskOutcome.Approved,
            null,
            pending.Version
        );
        await using (var write = OpenContext())
        {
            var engine = new WorkflowEngine(write, Parser(), Notifications(write, publisher));
            await Assert.ThrowsAsync<ValidationException>(() =>
                engine.CompleteTaskAsync(task.Id, colleague, decision)
            );
        }
        Assert.False(published);
        var unchanged = await ReadDelegationTaskAsync();
        Assert.Equal(
            (pending.Version, pending.DelegatedToUserId, pending.Status),
            (unchanged.Version, unchanged.DelegatedToUserId, unchanged.Status)
        );
        Assert.Null((await db.WorkflowTaskDelegations.SingleAsync()).EndedAt);
        Assert.False(
            await db.WorkflowHistory.AnyAsync(item =>
                item.EventType == WorkflowEventType.TaskCompleted
            )
        );
        Assert.False(
            await db.Notifications.AnyAsync(item =>
                item.Type == NotificationType.DelegatedTaskCompleted
            )
        );
        await AssertRuntimeIntegrityAsync();
        nextApprover.IsActive = true;
        await db.SaveChangesAsync();
        Assert.Equal("ITApproval", (await DecideAsync(task.Id, colleague, decision)).CurrentNodeId);
    }

    [Theory]
    [InlineData("delegate-delegate")]
    [InlineData("delegate-approve")]
    [InlineData("revoke-approve")]
    [InlineData("revoke-revoke")]
    [InlineData("approve-reject")]
    public async Task ConcurrentDelegationAndDecisionsHaveOnlyOneWinner(string race)
    {
        var colleague = await AddDelegationColleagueAsync();
        await SendAsync(Message(_version));
        var initial = await ReadDelegationTaskAsync();
        if (race is not ("delegate-delegate" or "delegate-approve"))
            await DelegateAsync(initial.Id, _hr, new(colleague, null, initial.Version));
        var task = await ReadDelegationTaskAsync();
        var version = task.Version;

        Task ApproveAsync(Guid actor) =>
            DecideAsync(task.Id, actor, new(WorkflowTaskOutcome.Approved, null, version));
        (Func<Task> First, Func<Task> Second) operations = race switch
        {
            "delegate-delegate" => (
                () => DelegateAsync(task.Id, _hr, new(colleague, null, version)),
                () => DelegateAsync(task.Id, _otherHr, new(colleague, null, version))
            ),
            "delegate-approve" => (
                () => DelegateAsync(task.Id, _hr, new(colleague, null, version)),
                () => ApproveAsync(_otherHr)
            ),
            "revoke-approve" => (
                () => RevokeAsync(task.Id, _hr, version),
                () => ApproveAsync(colleague)
            ),
            "revoke-revoke" => (
                () => RevokeAsync(task.Id, _hr, version),
                () => RevokeAsync(task.Id, _hr, version)
            ),
            _ => (
                () => ApproveAsync(colleague),
                () =>
                    DecideAsync(
                        task.Id,
                        colleague,
                        new(WorkflowTaskOutcome.Rejected, null, version)
                    )
            ),
        };
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = 0;
        var results = await Task.WhenAll(
            new[] { operations.First, operations.Second }.Select(operation =>
                Task.Run(async () =>
                {
                    if (Interlocked.Increment(ref ready) == 2)
                        gate.SetResult();
                    await gate.Task;
                    return await Record.ExceptionAsync(operation);
                })
            )
        );
        Assert.Single(results, error => error is null);
        Assert.True(
            Assert.Single(results, error => error is not null)
                is DbUpdateConcurrencyException
                    or UnauthorizedAccessException
        );

        await using var verify = OpenContext();
        var stored = await verify.WorkflowTasks.SingleAsync(item => item.Id == task.Id);
        var active = await verify.WorkflowTaskDelegations.SingleOrDefaultAsync(item =>
            item.EndedAt == null
        );
        Assert.Equal(active?.DelegatedToId, stored.DelegatedToUserId);
        if (stored.Status == WorkflowTaskStatus.Completed)
            Assert.Null(active);
        Assert.Equal(
            await verify.WorkflowTaskDelegations.CountAsync(),
            await verify.WorkflowHistory.CountAsync(item =>
                item.EventType == WorkflowEventType.TaskDelegated
            )
        );
        Assert.Equal(
            await verify.WorkflowTaskDelegations.CountAsync(),
            await verify.Notifications.CountAsync(item =>
                item.Type == NotificationType.WorkflowTaskDelegated
            )
        );
        await AssertRuntimeIntegrityAsync();
    }

    private async Task<Guid> AddDelegationColleagueAsync(bool secretary = false)
    {
        await using var db = OpenContext();
        var user = Employee(Guid.NewGuid(), HrUnit);
        if (secretary)
            user.UserRoles.Add(
                new UserRole
                {
                    Role = new Role { Name = "Secretary", Code = RoleCodes.Secretary },
                }
            );
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task<WorkflowTask> ReadDelegationTaskAsync()
    {
        await using var db = OpenContext();
        return await db.WorkflowTasks.AsNoTracking().SingleAsync();
    }

    private async Task DelegateAsync(Guid taskId, Guid userId, DelegateTaskDto request)
    {
        await using var db = OpenContext();
        await new WorkflowEngine(db, Parser()).DelegateTaskAsync(taskId, userId, request);
    }

    private async Task RevokeAsync(Guid taskId, Guid userId, Guid version)
    {
        await using var db = OpenContext();
        await new WorkflowEngine(db, Parser()).RevokeDelegationAsync(taskId, userId, new(version));
    }

    private async Task<WorkflowExecutionResult> DecideAsync(
        Guid taskId,
        Guid userId,
        CompleteWorkflowTaskDto request
    )
    {
        await using var db = OpenContext();
        return await new WorkflowEngine(db, Parser()).CompleteTaskAsync(taskId, userId, request);
    }

    private sealed class DelegationPublisher(Func<Guid[], Task> onRefresh) : INotificationPublisher
    {
        public Task NotifyChangedAsync(IEnumerable<Guid> userIds) => onRefresh(userIds.ToArray());
    }
}

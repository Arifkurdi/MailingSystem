using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Fact]
    public async Task SidebarReadsCurrentProfileBadgesWithAtMostTwoQueries()
    {
        await SendAsync(Message(_version));
        var unreadMail = await SendAsync(Message(to: [_hr, _otherHr]));
        var archivedMail = await SendAsync(Message(to: [_hr]));
        var commands = new List<string>();
        await using var db = OpenContext(commands.Add);
        await MailService(db).ArchiveAsync(archivedMail, _hr, MailboxSide.Recipient);
        var employee = await db.Users.SingleAsync(user => user.Id == _otherHr);
        employee.IsActive = false;
        await db.SaveChangesAsync();
        var sidebar = new SidebarQuery(db);

        commands.Clear();
        Assert.Equal(new(true, 1, 1), await sidebar.GetAsync(_hr, workflowsEnabled: true));
        Assert.Equal(2, commands.Count);

        commands.Clear();
        Assert.Equal(new(false, 1, 0), await sidebar.GetAsync(_hr, workflowsEnabled: false));
        Assert.Single(commands);

        commands.Clear();
        Assert.Equal(new(false, 0, 0), await sidebar.GetAsync(_otherHr, workflowsEnabled: true));
        Assert.Single(commands);

        commands.Clear();
        Assert.Equal(new(false, 0, 0), await sidebar.GetAsync(null, workflowsEnabled: true));
        Assert.Empty(commands);

        await MailService(db).SetReadStatusAsync(unreadMail, _hr, true);
        Assert.Equal(new(true, 0, 1), await sidebar.GetAsync(_hr, workflowsEnabled: true));
        Assert.Equal(new(true, 0, 0), await sidebar.GetAsync(_it, workflowsEnabled: true));
    }

    [Fact]
    public async Task TrackingShowsAnActionOnlyForTheRequestersEligibleCurrentTask()
    {
        var departmentMailId = await SendAsync(Message(_version));
        await using var db = OpenContext();
        var departmentInstance = await db.WorkflowInstances.SingleAsync(instance =>
            instance.MailId == departmentMailId
        );
        var queries = TaskService(db);
        var departmentTracking = Assert.IsType<WorkflowRequesterTrackingDto>(
            await queries.GetRequesterTrackingAsync(departmentInstance.Id, _sender)
        );
        Assert.Null(departmentTracking.ActionTaskId);
        Assert.Contains(departmentTracking.Activity, entry =>
            entry.Type == WorkflowEventType.TaskCreated
        );

        var version = NewVersion("Self review", xml: BpmnTestDiagrams.Sequential(_sender));
        db.WorkflowVersions.Add(version);
        await db.SaveChangesAsync();
        var ownMailId = await SendAsync(Message(version.Id));
        var task = Assert.Single((await queries.GetPendingTasksAsync(_sender)).Items);
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(task.Id, _sender)
        );
        var selfTracking = Assert.IsType<WorkflowRequesterTrackingDto>(
            await queries.GetRequesterTrackingAsync(task.InstanceId, _sender)
        );
        Assert.Equal(task.Id, selfTracking.ActionTaskId);

        var current = await db.WorkflowInstances.SingleAsync(instance =>
            instance.MailId == ownMailId
        );
        current.CurrentNodeId = "unexpected-node";
        departmentInstance.CurrentNodeId = "unexpected-node";
        await db.SaveChangesAsync();

        Assert.Empty((await queries.GetPendingTasksAsync(_sender)).Items);
        Assert.Null(await queries.GetTaskAsync(task.Id, _sender));
        Assert.Null(await MailService(db).GetByIdAsync(departmentMailId, _hr));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new WorkflowEngine(db, Parser()).CompleteTaskAsync(
                task.Id,
                _sender,
                new(WorkflowTaskOutcome.Approved, null, details.Version)
            )
        );
        var misaligned = Assert.IsType<WorkflowRequesterTrackingDto>(
            await queries.GetRequesterTrackingAsync(task.InstanceId, _sender)
        );
        Assert.Null(misaligned.ActionTaskId);
        Assert.DoesNotContain(misaligned.Activity, entry =>
            entry.Type == WorkflowEventType.TaskCreated
        );
    }

    [Fact]
    public async Task SharedPendingQueriesAndDetailsFollowEligibilityAndActualCompleter()
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var queries = TaskService(db);
        var pending = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        Assert.Equal(
            pending.Id,
            Assert.Single((await queries.GetPendingTasksAsync(_otherHr)).Items).Id
        );
        Assert.Equal(1, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(0, await queries.GetPendingCountAsync(_sender));
        Assert.Equal(0, await queries.GetPendingCountAsync(_it));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _sender));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _unrelated));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            queries.GetPendingTasksAsync(_inactiveHr)
        );
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(pending.Id, _hr)
        );
        Assert.Equal(
            [WorkflowTaskOutcome.Approved, WorkflowTaskOutcome.Rejected],
            details.AllowedOutcomes
        );
        Assert.Equal("<p>Please review.</p>", details.Mail.Body);
        Assert.False(details.Mail.Workflow!.CanTrack);

        await using (var transfer = OpenContext())
        {
            var employee = await transfer.Users.SingleAsync(user => user.Id == _otherHr);
            employee.OrganizationalUnitId = ItUnit;
            await transfer.SaveChangesAsync();
        }
        Assert.Null(await queries.GetTaskAsync(pending.Id, _otherHr));
        Assert.Equal(0, await queries.GetPendingCountAsync(_otherHr));
        await CompletePendingTaskAsync(_hr);
        Assert.Equal(0, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(1, await queries.GetPendingCountAsync(_otherHr));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _otherHr));
        Assert.Empty((await queries.GetCompletedTasksAsync(_otherHr)).Items);
        var completed = Assert.Single((await queries.GetCompletedTasksAsync(_hr)).Items);
        Assert.Equal(pending.Id, completed.Id);
        Assert.True(completed.IsDecisionTask);
        var completedDetails = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(pending.Id, _hr)
        );
        Assert.Empty(completedDetails.AllowedOutcomes);
        Assert.NotEqual(details.Version, completedDetails.Version);
        Assert.NotNull(completedDetails.CompletedByName);
        Assert.NotNull(completedDetails.Task.CompletedAt);
    }

    [Fact]
    public async Task TaskAndRequestPaginationPreservesStableDistinctRowsAndArchivedRequests()
    {
        var mails = new List<Guid>();
        for (var index = 0; index < 3; index++)
            mails.Add(await SendAsync(Message(_version)));

        var commands = new List<string>();
        await using var db = OpenContext(commands.Add);
        var queries = TaskService(db);
        await MailService(db).ArchiveAsync(mails[0], _sender, MailboxSide.Sender);
        var first = await queries.GetPendingTasksAsync(_hr, pageSize: 2);
        var last = await queries.GetPendingTasksAsync(_hr, page: int.MaxValue, pageSize: 2);
        Assert.Equal(3, first.TotalCount);
        Assert.Equal(3, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(2, last.Page);
        Assert.Single(last.Items);
        Assert.Empty(
            first.Items.Select(task => task.Id).Intersect(last.Items.Select(task => task.Id))
        );
        Assert.Equal(first.Items, (await queries.GetPendingTasksAsync(_hr, pageSize: 2)).Items);
        await Assert.ThrowsAsync<ValidationException>(() => queries.GetPendingTasksAsync(_hr, 0));
        await Assert.ThrowsAsync<ValidationException>(() =>
            queries.GetCompletedTasksAsync(_hr, pageSize: 101)
        );

        var requests = await queries.GetMyRequestsAsync(_sender, pageSize: 2);
        var lastRequest = await queries.GetMyRequestsAsync(_sender, page: 2, pageSize: 2);
        Assert.Equal(
            mails.Order(),
            requests.Items.Concat(lastRequest.Items).Select(request => request.MailId).Order()
        );
        Assert.All(requests.Items, request => Assert.Equal("HR Approval", request.CurrentTaskName));
        commands.Clear();
        var empty = await queries.GetMyRequestsAsync(_hr, page: 3, pageSize: 2);
        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalCount);
        Assert.Equal(1, empty.Page);
        Assert.Equal(2, empty.PageSize);
        Assert.Equal(2, commands.Count);
    }

    [Fact]
    public async Task CompletionOnlyTaskIsReadOnlyAfterCompletionAndHasAnUnambiguousOutcome()
    {
        Guid versionId;
        await using (var setup = OpenContext())
        {
            var version = NewVersion("Review", xml: BpmnTestDiagrams.Sequential(_hr));
            setup.WorkflowVersions.Add(version);
            await setup.SaveChangesAsync();
            versionId = version.Id;
        }
        await SendAsync(Message(versionId));
        await using var db = OpenContext();
        var queries = TaskService(db);
        var pending = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        Assert.Equal(0, await queries.GetPendingCountAsync(_otherHr));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _otherHr));
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(pending.Id, _hr)
        );
        Assert.Equal([WorkflowTaskOutcome.Approved], details.AllowedOutcomes);

        var api = new WorkflowTasksApiController(
            queries,
            new WorkflowEngine(db, Parser()),
            new TaskActor(_hr)
        );
        var invalid = Assert.IsType<ObjectResult>(
            await api.Complete(pending.Id, new(WorkflowTaskOutcome.Rejected, null, details.Version))
        );
        Assert.Equal(400, invalid.StatusCode);
        Assert.IsType<OkObjectResult>(
            await api.Complete(
                pending.Id,
                new(WorkflowTaskOutcome.Approved, "Reviewed", details.Version)
            )
        );
        var completed = Assert.Single((await queries.GetCompletedTasksAsync(_hr)).Items);
        Assert.False(completed.IsDecisionTask);
        Assert.Equal("Reviewed", (await queries.GetTaskAsync(pending.Id, _hr))?.Comment);
        var tracking = Assert.IsType<WorkflowTrackingDto>(
            await queries.GetTrackingAsync(pending.InstanceId, _sender)
        );
        var completion = Assert.Single(tracking.History, entry =>
            entry.EventType == WorkflowEventType.TaskCompleted
        );
        Assert.False(completion.IsDecisionTask);
        Assert.Equal("Reviewed", completion.Comment);
        Assert.Equal(WorkflowTaskOutcome.Approved, completion.Outcome);
    }

    [Fact]
    public async Task TrackingUsesOriginalVersionAndActualPathForInitiatorOnly()
    {
        var mailId = await SendAsync(Message(_version));
        await CompletePendingTaskAsync(_hr);
        await CompletePendingTaskAsync(_it, WorkflowTaskOutcome.Rejected, "Missing handover.");
        await using var db = OpenContext();
        var terminal = await db.WorkflowHistory.SingleAsync(entry =>
            entry.EventType == WorkflowEventType.InstanceRejected
        );
        var decision = await db.WorkflowHistory.SingleAsync(entry =>
            entry.EventType == WorkflowEventType.TaskCompleted && entry.PerformedById == _it
        );
        var priorApproval = await db.WorkflowHistory.SingleAsync(entry =>
            entry.EventType == WorkflowEventType.TaskCompleted && entry.PerformedById == _hr
        );
        terminal.CreatedAt = decision.CreatedAt;
        priorApproval.CreatedAt = decision.CreatedAt.AddSeconds(-1);
        var version = await db.WorkflowVersions.SingleAsync();
        version.Status = WorkflowVersionStatus.Superseded;
        await db.SaveChangesAsync();
        db.WorkflowVersions.Add(
            new WorkflowVersion
            {
                WorkflowDefinitionId = version.WorkflowDefinitionId,
                VersionNumber = 2,
                CreatedById = _sender,
                Status = WorkflowVersionStatus.Published,
                BpmnXml = BpmnTestDiagrams.Sequential(_hr),
            }
        );
        await db.SaveChangesAsync();
        var summary = Assert.IsType<WorkflowSummaryDto>(
            (await MailService(db).GetByIdAsync(mailId, _sender))?.Workflow
        );
        Assert.True(summary.CanTrack);
        var queries = TaskService(db);
        var tracking = Assert.IsType<WorkflowTrackingDto>(
            await queries.GetTrackingAsync(summary.InstanceId, _sender)
        );
        Assert.Equal(1, tracking.VersionNumber);
        Assert.Equal(ResignationXml, tracking.BpmnXml);
        Assert.Equal(WorkflowInstanceStatus.Rejected, tracking.Status);
        Assert.Equal("RejectedEnd", tracking.CurrentNodeId);
        Assert.Contains("ITDecline", tracking.TraversedFlowIds);
        Assert.DoesNotContain("ITAccept", tracking.TraversedFlowIds);
        Assert.DoesNotContain("FinanceApproval", tracking.VisitedNodeIds);
        Assert.Equal(new[] { "HRApproval", "ITApproval" }, tracking.CompletedTaskNodeIds);
        Assert.Contains(tracking.History, entry =>
            entry.Outcome == WorkflowTaskOutcome.Rejected
            && entry.TaskName == "IT Approval"
            && entry.PerformedByName is not null
        );
        Assert.Equal(
            new[] { decision.Id, terminal.Id }.Order(),
            tracking
                .History.Where(entry => entry.Id == decision.Id || entry.Id == terminal.Id)
                .Select(entry => entry.Id)
        );
        var requester = Assert.IsType<WorkflowRequesterTrackingDto>(
            await queries.GetRequesterTrackingAsync(summary.InstanceId, _sender)
        );
        Assert.Equal("Resignation request", requester.Title);
        Assert.Equal(WorkflowInstanceStatus.Rejected, requester.Status);
        Assert.Null(requester.ActionTaskId);
        Assert.Equal("Missing handover.", requester.DecisionReason);
        Assert.Equal(WorkflowEventType.InstanceRejected, requester.Activity[0].Type);
        Assert.Single(requester.Activity, entry =>
            entry.Type == WorkflowEventType.InstanceRejected
            || entry.Outcome == WorkflowTaskOutcome.Rejected
        );
        Assert.DoesNotContain(requester.Activity, entry =>
            entry.TaskName == "Finance Approval"
            || entry.Type
                is WorkflowEventType.NodeEntered
                    or WorkflowEventType.TransitionTaken
                    or WorkflowEventType.TaskCreated
        );
        foreach (var employee in new[] { _hr, _it, _unrelated })
            Assert.Null(await queries.GetRequesterTrackingAsync(summary.InstanceId, employee));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            queries.GetTrackingAsync(summary.InstanceId, _inactiveHr)
        );
    }

    [Fact]
    public async Task MvcAndApiEnforceDirectAccessAndReportConflictingDecisions()
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var queries = TaskService(db);
        var task = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(task.Id, _hr)
        );
        var initiator = new WorkflowTasksController(queries, new TaskActor(_sender));
        Assert.IsType<NotFoundResult>(await initiator.Details(task.Id));
        Assert.IsType<ViewResult>(await initiator.Tracking(task.InstanceId));
        var approver = new WorkflowTasksController(queries, new TaskActor(_hr));
        Assert.IsType<ViewResult>(await approver.Details(task.Id));
        Assert.IsType<NotFoundResult>(await approver.Tracking(task.InstanceId));
        var inactive = new WorkflowTasksController(queries, new TaskActor(_inactiveHr));
        Assert.Equal(
            403,
            Assert.IsType<StatusCodeResult>(await inactive.Details(task.Id)).StatusCode
        );

        var engine = new WorkflowEngine(db, Parser());
        var dto = new CompleteWorkflowTaskDto(WorkflowTaskOutcome.Approved, null, details.Version);
        var denied = new WorkflowTasksApiController(queries, engine, new TaskActor(_unrelated));
        Assert.Equal(
            403,
            Assert.IsType<ObjectResult>(await denied.Complete(task.Id, dto)).StatusCode
        );
        var api = new WorkflowTasksApiController(queries, engine, new TaskActor(_hr));
        Assert.Equal(
            404,
            Assert.IsType<ObjectResult>(await api.Complete(Guid.NewGuid(), dto)).StatusCode
        );
        Assert.Equal(
            409,
            Assert
                .IsType<ObjectResult>(
                    await api.Complete(task.Id, dto with { Version = Guid.NewGuid() })
                )
                .StatusCode
        );
        Assert.IsType<OkObjectResult>(await api.Complete(task.Id, dto));
        Assert.Equal(409, Assert.IsType<ObjectResult>(await api.Complete(task.Id, dto)).StatusCode);
    }

    [Fact]
    public async Task ApiReportsFailedNextAssignmentAndLeavesTaskPending()
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var employee = await db.Users.SingleAsync(user => user.Id == _it);
        employee.IsActive = false;
        await db.SaveChangesAsync();
        var queries = TaskService(db);
        var pending = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(pending.Id, _hr)
        );
        var api = new WorkflowTasksApiController(
            queries,
            new WorkflowEngine(db, Parser()),
            new TaskActor(_hr)
        );

        var failed = await api.Complete(
            pending.Id,
            new(WorkflowTaskOutcome.Approved, "Reviewed", details.Version)
        );

        Assert.Equal(400, Assert.IsType<ObjectResult>(failed).StatusCode);
        await using var verify = OpenContext();
        var stillPending = Assert.IsType<WorkflowTaskDetailsDto>(
            await TaskService(verify).GetTaskAsync(pending.Id, _hr)
        );
        Assert.Equal(details.Version, stillPending.Version);
        Assert.Equal(WorkflowTaskStatus.Pending, stillPending.Task.Status);
        Assert.False(
            await verify.WorkflowHistory.AnyAsync(entry =>
                entry.EventType == WorkflowEventType.TaskCompleted
            )
        );
    }

    [Fact]
    public void CompleteRequestRequiresAnExplicitOutcomeAndVersion()
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CompleteWorkflowTaskDto>(
                """{"version":"bf47900d-b108-463f-996f-83ad1b0f399d"}""",
                JsonSerializerOptions.Web
            )
        );
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CompleteWorkflowTaskDto>(
                """{"outcome":0}""",
                JsonSerializerOptions.Web
            )
        );
    }

    private static WorkflowTaskService TaskService(AppDbContext db) =>
        new(
            new WorkflowTaskRepository(
                db,
                Parser(),
                MailService(db),
                new UserRepository(db),
                new WorkflowTaskAccess(db)
            )
        );

    private sealed record TaskActor(Guid UserId) : ICurrentUser;
}

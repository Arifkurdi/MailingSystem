using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Fact]
    public async Task SharedPendingQueriesAndDetailsFollowEligibilityAndActualCompleter()
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var queries = TaskService(db);
        var pending = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        Assert.Equal(pending.Id, Assert.Single((await queries.GetPendingTasksAsync(_otherHr)).Items).Id);
        Assert.Equal(1, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(0, await queries.GetPendingCountAsync(_sender));
        Assert.Equal(0, await queries.GetPendingCountAsync(_it));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _sender));
        Assert.Null(await queries.GetTaskAsync(pending.Id, _unrelated));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => queries.GetPendingTasksAsync(_inactiveHr));
        var details = Assert.IsType<WorkflowTaskDetailsDto>(await queries.GetTaskAsync(pending.Id, _hr));
        Assert.Equal([WorkflowTaskOutcome.Approved, WorkflowTaskOutcome.Rejected], details.AllowedOutcomes);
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
        var completedDetails = Assert.IsType<WorkflowTaskDetailsDto>(await queries.GetTaskAsync(pending.Id, _hr));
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

        await using var db = OpenContext();
        var queries = TaskService(db);
        await MailService(db).ArchiveAsync(mails[0], _sender, MailboxSide.Sender);
        var first = await queries.GetPendingTasksAsync(_hr, pageSize: 2);
        var last = await queries.GetPendingTasksAsync(_hr, page: int.MaxValue, pageSize: 2);
        Assert.Equal(3, first.TotalCount);
        Assert.Equal(3, await queries.GetPendingCountAsync(_hr));
        Assert.Equal(2, last.Page);
        Assert.Single(last.Items);
        Assert.Empty(first.Items.Select(task => task.Id).Intersect(last.Items.Select(task => task.Id)));
        Assert.Equal(first.Items, (await queries.GetPendingTasksAsync(_hr, pageSize: 2)).Items);
        await Assert.ThrowsAsync<ValidationException>(() => queries.GetPendingTasksAsync(_hr, 0));
        await Assert.ThrowsAsync<ValidationException>(() => queries.GetCompletedTasksAsync(_hr, pageSize: 101));

        var requests = await queries.GetMyRequestsAsync(_sender, pageSize: 2);
        var lastRequest = await queries.GetMyRequestsAsync(_sender, page: 2, pageSize: 2);
        Assert.Equal(mails.Order(), requests.Items.Concat(lastRequest.Items).Select(request => request.MailId).Order());
        Assert.All(requests.Items, request => Assert.Equal("HR Approval", request.CurrentTaskName));
        Assert.Empty((await queries.GetMyRequestsAsync(_hr)).Items);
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
        var details = Assert.IsType<WorkflowTaskDetailsDto>(await queries.GetTaskAsync(pending.Id, _hr));
        Assert.Equal([WorkflowTaskOutcome.Approved], details.AllowedOutcomes);

        var api = new WorkflowTasksApiController(queries, new WorkflowEngine(db, Parser()), new TaskActor(_hr));
        var invalid = Assert.IsType<ObjectResult>(await api.Complete(pending.Id, new(WorkflowTaskOutcome.Rejected, null, details.Version)));
        Assert.Equal(400, invalid.StatusCode);
        Assert.IsType<OkObjectResult>(await api.Complete(pending.Id, new(WorkflowTaskOutcome.Approved, "Reviewed", details.Version)));
        var completed = Assert.Single((await queries.GetCompletedTasksAsync(_hr)).Items);
        Assert.False(completed.IsDecisionTask);
        Assert.Equal("Reviewed", (await queries.GetTaskAsync(pending.Id, _hr))?.Comment);
        var tracking = Assert.IsType<WorkflowTrackingDto>(await queries.GetTrackingAsync(pending.InstanceId, _sender));
        var completion = Assert.Single(tracking.History, entry => entry.EventType == WorkflowEventType.TaskCompleted);
        Assert.False(completion.IsDecisionTask);
        Assert.Equal("Reviewed", completion.Comment);
        Assert.Equal(WorkflowTaskOutcome.Approved, completion.Outcome);
    }

    [Fact]
    public async Task TrackingUsesOriginalVersionAndActualPathForInitiatorOnly()
    {
        var mailId = await SendAsync(Message(_version));
        await CompletePendingTaskAsync(_hr);
        await CompletePendingTaskAsync(_it, WorkflowTaskOutcome.Rejected);
        await using var db = OpenContext();
        var version = await db.WorkflowVersions.SingleAsync();
        version.Status = WorkflowVersionStatus.Superseded;
        await db.SaveChangesAsync();
        db.WorkflowVersions.Add(new WorkflowVersion
        {
            WorkflowDefinitionId = version.WorkflowDefinitionId, VersionNumber = 2, CreatedById = _sender,
            Status = WorkflowVersionStatus.Published, BpmnXml = BpmnTestDiagrams.Sequential(_hr),
        });
        await db.SaveChangesAsync();
        var summary = Assert.IsType<WorkflowSummaryDto>((await MailService(db).GetByIdAsync(mailId, _sender))?.Workflow);
        Assert.True(summary.CanTrack);
        var queries = TaskService(db);
        var tracking = Assert.IsType<WorkflowTrackingDto>(await queries.GetTrackingAsync(summary.InstanceId, _sender));
        Assert.Equal(1, tracking.VersionNumber);
        Assert.Equal(ResignationXml, tracking.BpmnXml);
        Assert.Equal(WorkflowInstanceStatus.Rejected, tracking.Status);
        Assert.Equal("RejectedEnd", tracking.CurrentNodeId);
        Assert.Contains("ITDecline", tracking.TraversedFlowIds);
        Assert.DoesNotContain("ITAccept", tracking.TraversedFlowIds);
        Assert.DoesNotContain("FinanceApproval", tracking.VisitedNodeIds);
        Assert.Equal(new[] { "HRApproval", "ITApproval" }, tracking.CompletedTaskNodeIds);
        Assert.Contains(tracking.History, entry => entry.Outcome == WorkflowTaskOutcome.Rejected &&
            entry.TaskName == "IT Approval" && entry.PerformedByName is not null);
        var requester = Assert.IsType<WorkflowRequesterTrackingDto>(await queries.GetRequesterTrackingAsync(summary.InstanceId, _sender));
        Assert.Equal("Resignation request", requester.Title);
        Assert.Equal(WorkflowInstanceStatus.Rejected, requester.Status);
        Assert.Null(requester.ActionTaskId);
        Assert.Equal(WorkflowEventType.InstanceRejected, requester.Activity[0].Type);
        Assert.Single(requester.Activity, entry => entry.Type == WorkflowEventType.InstanceRejected || entry.Outcome == WorkflowTaskOutcome.Rejected);
        Assert.DoesNotContain(requester.Activity, entry => entry.TaskName == "Finance Approval" ||
            entry.Type is WorkflowEventType.NodeEntered or WorkflowEventType.TransitionTaken or WorkflowEventType.TaskCreated);
        foreach (var employee in new[] { _hr, _it, _unrelated })
            Assert.Null(await queries.GetRequesterTrackingAsync(summary.InstanceId, employee));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => queries.GetTrackingAsync(summary.InstanceId, _inactiveHr));
    }

    [Fact]
    public async Task MvcAndApiEnforceDirectAccessAndReportConflictingDecisions()
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var queries = TaskService(db);
        var task = Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items);
        var details = Assert.IsType<WorkflowTaskDetailsDto>(await queries.GetTaskAsync(task.Id, _hr));
        var initiator = new WorkflowTasksController(queries, new TaskActor(_sender));
        Assert.IsType<NotFoundResult>(await initiator.Details(task.Id));
        Assert.IsType<ViewResult>(await initiator.Tracking(task.InstanceId));
        var approver = new WorkflowTasksController(queries, new TaskActor(_hr));
        Assert.IsType<ViewResult>(await approver.Details(task.Id));
        Assert.IsType<NotFoundResult>(await approver.Tracking(task.InstanceId));
        var inactive = new WorkflowTasksController(queries, new TaskActor(_inactiveHr));
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await inactive.Details(task.Id)).StatusCode);

        var engine = new WorkflowEngine(db, Parser());
        var dto = new CompleteWorkflowTaskDto(WorkflowTaskOutcome.Approved, null, details.Version);
        var denied = new WorkflowTasksApiController(queries, engine, new TaskActor(_unrelated));
        Assert.Equal(403, Assert.IsType<ObjectResult>(await denied.Complete(task.Id, dto)).StatusCode);
        var api = new WorkflowTasksApiController(queries, engine, new TaskActor(_hr));
        Assert.Equal(404, Assert.IsType<ObjectResult>(await api.Complete(Guid.NewGuid(), dto)).StatusCode);
        Assert.Equal(409, Assert.IsType<ObjectResult>(await api.Complete(task.Id, dto with { Version = Guid.NewGuid() })).StatusCode);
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
        var details = Assert.IsType<WorkflowTaskDetailsDto>(await queries.GetTaskAsync(pending.Id, _hr));
        var api = new WorkflowTasksApiController(queries, new WorkflowEngine(db, Parser()), new TaskActor(_hr));

        var failed = await api.Complete(pending.Id, new(WorkflowTaskOutcome.Approved, "Reviewed", details.Version));

        Assert.Equal(400, Assert.IsType<ObjectResult>(failed).StatusCode);
        await using var verify = OpenContext();
        var stillPending = Assert.IsType<WorkflowTaskDetailsDto>(await TaskService(verify).GetTaskAsync(pending.Id, _hr));
        Assert.Equal(details.Version, stillPending.Version);
        Assert.Equal(WorkflowTaskStatus.Pending, stillPending.Task.Status);
        Assert.False(await verify.WorkflowHistory.AnyAsync(entry => entry.EventType == WorkflowEventType.TaskCompleted));
    }

    [Fact]
    public void CompleteRequestRequiresAnExplicitOutcomeAndVersion()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CompleteWorkflowTaskDto>(
            """{"version":"bf47900d-b108-463f-996f-83ad1b0f399d"}""", JsonSerializerOptions.Web));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CompleteWorkflowTaskDto>(
            """{"outcome":0}""", JsonSerializerOptions.Web));
    }

    private static WorkflowTaskService TaskService(AppDbContext db) => new(db, Parser(), MailService(db));

    private sealed record TaskActor(Guid UserId) : ICurrentUser;
}

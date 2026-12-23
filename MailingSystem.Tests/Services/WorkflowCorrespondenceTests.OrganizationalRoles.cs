using MailingSystem.Core.Constants;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Fact]
    public async Task DepartmentTaskGrantsSecretariesReadOnlyAccessAcrossTasksMailAndAttachments()
    {
        await using var db = OpenContext();
        var secretaryId = Guid.NewGuid();
        var ordinaryId = Guid.NewGuid();
        var secretary = new Role { Name = "Secretary", Code = RoleCodes.Secretary };
        db.Users.AddRange(Employee(secretaryId, HrUnit), Employee(ordinaryId, HrUnit));
        db.UserRoles.AddRange(
            new UserRole { UserId = secretaryId, Role = secretary },
            new UserRole { UserId = _hr, Role = secretary }
        );
        await db.SaveChangesAsync();

        var draft = await CreateDraftAsync(Message(_version));
        var attachments = Attachments(db, StorageOptions());
        var attachment = await attachments.UploadAsync(
            draft,
            _sender,
            "request.txt",
            Text("request")
        );
        await SendDraftAsync(draft, Message(_version));
        var task = await db.WorkflowTasks.SingleAsync();
        var queries = TaskService(db);
        var access = new WorkflowTaskAccess(db);

        Assert.Equal(
            new[] { _hr, _otherHr }.Order(),
            await access
                .EligibleUsers(new(AssignmentType.Department, DepartmentId: HrUnit))
                .Select(employee => employee.Id)
                .OrderBy(id => id)
                .ToListAsync()
        );
        Assert.Equal(
            new[] { _hr, _otherHr }.Order(),
            await db
                .Notifications.Where(item => item.WorkflowTaskId == task.Id)
                .Select(item => item.UserId)
                .OrderBy(id => id)
                .ToListAsync()
        );
        var manager = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(task.Id, _hr)
        );
        Assert.True(manager.CanComplete);
        Assert.True(manager.CanAssist);
        Assert.True(manager.Task.RequiresDepartmentManager);
        Assert.False(
            Assert.Single((await queries.GetPendingTasksAsync(_hr)).Items).IsAssistanceOnly
        );
        Assert.True(
            Assert.Single((await queries.GetPendingTasksAsync(secretaryId)).Items).IsAssistanceOnly
        );
        Assert.Equal(0, await queries.GetPendingCountAsync(secretaryId));
        Assert.Equal(0, (await new SidebarQuery(db).GetAsync(secretaryId, true)).PendingCount);

        var assistance = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(task.Id, secretaryId)
        );
        Assert.False(assistance.CanComplete);
        Assert.True(assistance.CanAssist);
        Assert.Empty(assistance.AllowedOutcomes);
        Assert.NotNull(await MailService(db).GetByIdAsync(draft, secretaryId));
        await AssertAttachmentReadAsync(
            attachments,
            attachment.Id,
            secretaryId,
            "request.txt",
            "request"
        );
        Assert.Null(await queries.GetTaskAsync(task.Id, ordinaryId));
        Assert.Null(await MailService(db).GetByIdAsync(draft, ordinaryId));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            attachments.DownloadAsync(attachment.Id, ordinaryId)
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new WorkflowEngine(db, Parser()).CompleteTaskAsync(
                task.Id,
                secretaryId,
                new(WorkflowTaskOutcome.Approved, null, task.Version)
            )
        );

        await CompletePendingTaskAsync(_hr);
        Assert.Null(await queries.GetTaskAsync(task.Id, secretaryId));
        Assert.Null(await MailService(db).GetByIdAsync(draft, secretaryId));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            attachments.DownloadAsync(attachment.Id, secretaryId)
        );
        await AssertAttachmentReadAsync(attachments, attachment.Id, _hr, "request.txt", "request");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RoleTaskReevaluatesMembershipAcrossExecutionAndDirectoryChanges(
        bool specificEmployee
    )
    {
        await using var db = OpenContext();
        var role = new Role { Name = "Accountant", Code = "ACCOUNTANT" };
        var lateMember = Guid.NewGuid();
        db.Users.Add(Employee(lateMember, HrUnit));
        db.UserRoles.AddRange(
            new[] { _hr, _otherHr, _it, _inactiveHr }.Select(id => new UserRole
            {
                UserId = id,
                Role = role,
            })
        );
        var version = NewVersion(
            "Role review",
            xml: RoleReviewXml(role.Id, specificEmployee ? _hr : null)
        );
        db.WorkflowVersions.Add(version);
        await db.SaveChangesAsync();

        var mailId = await SendAsync(Message(version.Id));
        var task = await db.WorkflowTasks.SingleAsync();
        Assert.Equal(
            (specificEmployee ? _hr : (Guid?)null, (Guid?)HrUnit, (Guid?)role.Id),
            (task.AssignedUserId, task.AssignedUnitId, task.AssignedRoleId)
        );
        var queries = TaskService(db);
        var access = new WorkflowTaskAccess(db);
        var assignment = new TaskAssignment(
            AssignmentType.Role,
            task.AssignedUserId,
            HrUnit,
            role.Id
        );
        var expected = specificEmployee ? new[] { _hr } : new[] { _hr, _otherHr };
        Assert.Equal(
            expected.Order(),
            await db
                .Notifications.Where(item => item.WorkflowTaskId == task.Id)
                .Select(item => item.UserId)
                .OrderBy(id => id)
                .ToListAsync()
        );
        var details = Assert.IsType<WorkflowTaskDetailsDto>(
            await queries.GetTaskAsync(task.Id, _hr)
        );
        Assert.Equal("Accountant", details.Task.AssignedRoleName);
        Assert.True(details.CanComplete);
        Assert.False(details.CanAssist);
        Assert.Null(await queries.GetTaskAsync(task.Id, _it));
        Assert.Null(await MailService(db).GetByIdAsync(mailId, _it));

        var engine = new WorkflowEngine(db, Parser());
        var decision = new CompleteWorkflowTaskDto(
            WorkflowTaskOutcome.Approved,
            null,
            task.Version
        );
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            engine.CompleteTaskAsync(task.Id, _it, decision)
        );
        if (specificEmployee)
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                engine.CompleteTaskAsync(task.Id, _otherHr, decision)
            );

        var selected = await db.Users.SingleAsync(employee => employee.Id == _hr);
        selected.OrganizationalUnitId = ItUnit;
        db.UserRoles.Add(new UserRole { UserId = lateMember, RoleId = role.Id });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            engine.CompleteTaskAsync(task.Id, _hr, decision)
        );
        Assert.Null(await MailService(db).GetByIdAsync(mailId, _hr));
        var eligible = await access.EligibleUsers(assignment).Select(user => user.Id).ToListAsync();
        foreach (var employee in new[] { _hr, _otherHr, _it, _inactiveHr, lateMember })
            Assert.Equal(
                eligible.Contains(employee),
                await access.CanCompleteAsync(task.Id, employee)
            );
        Assert.Equal(!specificEmployee, await access.CanCompleteAsync(task.Id, lateMember));
        Assert.False(
            await db.Notifications.AnyAsync(item =>
                item.WorkflowTaskId == task.Id && item.UserId == lateMember
            )
        );

        selected.OrganizationalUnitId = HrUnit;
        var assignedMembership = await db.UserRoles.SingleAsync(item =>
            item.UserId == _hr && item.RoleId == role.Id
        );
        db.UserRoles.Remove(assignedMembership);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            engine.CompleteTaskAsync(task.Id, _hr, decision)
        );
        Assert.Null(await queries.GetTaskAsync(task.Id, _hr));

        role.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await access.EligibleUsers(assignment).ToListAsync());
        Assert.False(await access.CanCompleteAsync(task.Id, _otherHr));
        role.IsActive = true;
        db.UserRoles.Add(new UserRole { UserId = _hr, RoleId = role.Id });
        await db.SaveChangesAsync();

        var completed = await engine.CompleteTaskAsync(
            task.Id,
            specificEmployee ? _hr : lateMember,
            decision
        );
        Assert.Equal(WorkflowInstanceStatus.Completed, completed.Status);
    }

    private static string RoleReviewXml(Guid roleId, Guid? userId = null)
    {
        var user = userId is Guid id ? $" assignedUser=\"{id}\"" : "";
        return BpmnTestDiagrams
            .Sequential(Guid.Empty)
            .Replace(
                $"assignmentType=\"user\" assignedUser=\"{Guid.Empty}\"",
                $"assignmentType=\"role\" assignedDepartment=\"{HrUnit}\" assignedRole=\"{roleId}\"{user}"
            );
    }
}

using System.Net;
using System.Net.Http.Json;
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
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task DesignerDirectoryRoutes_FilterMembersAndUseTheWorkflowEnvironmentGate(
        string environment
    )
    {
        var role = new Role { Code = "AUDITOR", Name = "Auditor" };
        var inactiveRole = new Role
        {
            Code = "FORMER",
            Name = "Former",
            IsActive = false,
        };
        var inactiveOnlyRole = new Role { Code = "RETIRED", Name = "Retired" };
        await using (var db = OpenContext())
        {
            db.UserRoles.AddRange(
                new UserRole { UserId = _hr, Role = role },
                new UserRole { UserId = _it, Role = role },
                new UserRole { UserId = _inactiveHr, Role = role },
                new UserRole { UserId = _hr, Role = inactiveRole },
                new UserRole { UserId = _inactiveHr, Role = inactiveOnlyRole }
            );
            await db.SaveChangesAsync();
        }

        var builder = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = environment,
                ApplicationName = typeof(UsersController).Assembly.GetName().Name,
            }
        );
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews();
        builder.Services.AddAntiforgery();
        builder.Services.AddScoped<ICurrentUser>(_ => new TaskActor(_hr));
        builder.Services.AddScoped<AppDbContext>(_ => OpenContext());
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
        builder.Services.AddScoped<IMailRepository, MailRepository>();
        builder.Services.AddScoped<IWorkflowRepository, WorkflowRepository>();
        builder.Services.AddScoped<IWorkflowTaskRepository, WorkflowTaskRepository>();
        builder.Services.AddScoped<WorkflowTaskAccess>();
        builder.Services.AddScoped<IUserService>(services => new UserService(
            services.GetRequiredService<IUserRepository>()
        ));
        builder.Services.AddScoped<IOrganizationalUnitService, OrganizationalUnitService>();
        builder.Services.AddScoped<IRoleService, RoleService>();
        builder.Services.AddScoped<IWorkflowService>(services => new WorkflowService(
            services.GetRequiredService<IWorkflowRepository>(),
            services.GetRequiredService<BpmnParser>()
        ));
        builder.Services.AddScoped<IWorkflowEngine, WorkflowEngine>();
        builder.Services.AddScoped<INotificationService, NotificationService>();
        builder.Services.AddScoped<IMailService>(services => new MailService(
            services.GetRequiredService<IMailRepository>(),
            services.GetRequiredService<IWorkflowEngine>(),
            services.GetRequiredService<INotificationService>()
        ));
        builder.Services.AddScoped<IWorkflowTaskService>(services => new WorkflowTaskService(
            services.GetRequiredService<IWorkflowTaskRepository>()
        ));
        builder.Services.AddScoped<BpmnValidator>();
        builder.Services.AddScoped<BpmnParser>();
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var roles = $"/api/organizational-units/{HrUnit}/roles";
        var search = $"/api/users/search?departmentId={HrUnit}&roleId={role.Id}";
        var assignee = $"/api/workflows/assignees/{_hr}?departmentId={HrUnit}&roleId={role.Id}";
        if (environment == "Production")
        {
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await client.GetAsync($"/api/users/search?q={_hr:N}")).StatusCode
            );
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(roles)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(search)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await client.GetAsync($"/api/users/search?ROLEID={role.Id}")).StatusCode
            );
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(assignee)).StatusCode);
            return;
        }

        var ordinarySearch = await client.GetFromJsonAsync<UserDto[]>(
            $"/api/users/search?q={_hr:N}"
        );
        Assert.Equal(_hr, Assert.Single(ordinarySearch!).Id);
        var departmentRoles = (await client.GetFromJsonAsync<RoleDto[]>(roles))!;
        Assert.Equal(new[] { "AUDITOR", "MANAGER" }, departmentRoles.Select(item => item.Code));
        Assert.Equal(new RoleDto(role.Id, role.Name, role.Code), departmentRoles[0]);
        var financeRoles = (
            await client.GetFromJsonAsync<RoleDto[]>(
                $"/api/organizational-units/{FinanceUnit}/roles"
            )
        )!;
        Assert.Equal("MANAGER", Assert.Single(financeRoles).Code);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/organizational-units/{Guid.NewGuid()}/roles")).StatusCode
        );
        Assert.Equal(_hr, Assert.Single((await client.GetFromJsonAsync<UserDto[]>(search))!).Id);
        Assert.Empty((await client.GetFromJsonAsync<UserDto[]>($"{search}&q={_it:N}"))!);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/users/search?roleId=invalid")).StatusCode
        );
        Assert.Equal(_hr, (await client.GetFromJsonAsync<UserDto>(assignee))!.Id);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await client.GetAsync(assignee.Replace(_hr.ToString(), _inactiveHr.ToString()))
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync(assignee.Replace(_hr.ToString(), _it.ToString()))).StatusCode
        );
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task TaskRoutesEnforceEnvironmentAuthorizationAndAntiforgery(string environment)
    {
        await using var db = OpenContext();
        var secretaryId = await AddDelegationColleagueAsync(secretary: true);
        var draftId = await CreateDraftAsync(Message(_version));
        var storage = StorageOptions();
        var attachment = await Attachments(db, storage)
            .UploadAsync(draftId, _sender, "request.txt", Text("request"));
        await SendDraftAsync(draftId, Message(_version));
        var noticeId = await db
            .Notifications.Where(item => item.UserId == _hr)
            .Select(item => item.Id)
            .SingleAsync();
        var task = Assert.Single((await TaskService(db).GetPendingTasksAsync(_hr)).Items);
        var version = (await TaskService(db).GetTaskAsync(task.Id, _hr))!.Version;
        var builder = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = environment,
                ApplicationName = typeof(WorkflowTasksController).Assembly.GetName().Name,
            }
        );
        builder.Logging.ClearProviders();
        builder.Configuration["WorkflowAudit:StaffIds:0"] = _hr.ToString();
        builder.Configuration["WorkflowAudit:StaffIds:1"] = _inactiveHr.ToString();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options =>
            options.Filters.Add(new StatusOnlyViewFilter())
        );
        builder.Services.AddAntiforgery();
        builder.Services.AddLocalization();
        builder.Services.AddSingleton(storage);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser>(services =>
        {
            var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext!;
            return new TaskActor(Guid.Parse(http.Request.Headers["X-Test-Employee"].ToString()));
        });
        builder.Services.AddScoped<AppDbContext>(_ => OpenContext());
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
        builder.Services.AddScoped<IMailRepository, MailRepository>();
        builder.Services.AddScoped<IWorkflowRepository, WorkflowRepository>();
        builder.Services.AddScoped<IWorkflowTaskRepository, WorkflowTaskRepository>();
        builder.Services.AddScoped<WorkflowTaskAccess>();
        builder.Services.AddScoped<BpmnValidator>();
        builder.Services.AddScoped<BpmnParser>();
        builder.Services.AddScoped<IWorkflowEngine, WorkflowEngine>();
        builder.Services.AddScoped<IMailService>(services => new MailService(
            services.GetRequiredService<IMailRepository>(),
            services.GetRequiredService<IWorkflowEngine>(),
            services.GetRequiredService<INotificationService>()
        ));
        builder.Services.AddScoped<IWorkflowTaskService>(services => new WorkflowTaskService(
            services.GetRequiredService<IWorkflowTaskRepository>()
        ));
        builder.Services.AddScoped<IWorkflowService>(services => new WorkflowService(
            services.GetRequiredService<IWorkflowRepository>(),
            services.GetRequiredService<BpmnParser>()
        ));
        builder.Services.AddScoped<INotificationService, NotificationService>();
        builder.Services.AddScoped<IAttachmentService>(services =>
            Attachments(services.GetRequiredService<AppDbContext>(), storage)
        );
        await using var app = builder.Build();
        app.MapControllers();
        app.MapGet("/test-token", (HttpContext http, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(http).RequestToken!
        );
        await app.StartAsync();

        var address = new Uri(app.Urls.Single());
        using var approver = Client(address, _hr);
        using var initiator = Client(address, _sender);
        using var unrelated = Client(address, _unrelated);
        using var inactiveStaff = Client(address, _inactiveHr);
        using var secretary = Client(address, secretaryId);
        var details = $"/WorkflowTasks/Details/{task.Id}";
        var tracking = $"/WorkflowTasks/Tracking/{task.InstanceId}";
        var audit = $"/WorkflowTasks/Audit/Instances/{task.InstanceId}";
        var complete = $"/api/workflow-tasks/{task.Id}/complete";
        var candidates = $"/api/workflow-tasks/{task.Id}/delegation-candidates";
        var delegateUrl = $"/api/workflow-tasks/{task.Id}/delegate";
        var revokeUrl = $"/api/workflow-tasks/{task.Id}/revoke-delegation";
        var mailUrl = $"/api/mails/{draftId}";
        var download = $"/api/attachments/{attachment.Id}/download";
        var preview = $"/api/attachments/{attachment.Id}/preview";
        var readNotice = $"/api/notifications/{noticeId}/read";
        var decision = new CompleteWorkflowTaskDto(WorkflowTaskOutcome.Approved, null, version);
        var delegation = new DelegateTaskDto(_otherHr, "Cover the task", version);
        if (environment == "Production")
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(details)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await initiator.GetAsync(tracking)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(audit)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await approver.PostAsJsonAsync(complete, decision)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await approver.GetAsync(candidates)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await approver.PostAsJsonAsync(delegateUrl, delegation)).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (
                    await approver.PostAsJsonAsync(revokeUrl, new RevokeDelegationDto(version))
                ).StatusCode
            );
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(mailUrl)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(download)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await approver.GetAsync("/api/notifications")).StatusCode
            );
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (
                    await approver.PostAsJsonAsync(
                        $"/api/workflows/versions/{_version}/publish",
                        new { version }
                    )
                ).StatusCode
            );
            return;
        }

        Assert.Equal(HttpStatusCode.OK, (await approver.GetAsync(details)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await unrelated.GetAsync(details)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await initiator.GetAsync(tracking)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(tracking)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await approver.GetAsync(audit)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await initiator.GetAsync(audit)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await inactiveStaff.GetAsync(audit)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await approver.PostAsJsonAsync(complete, decision)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await approver.PostAsJsonAsync(delegateUrl, delegation)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await approver.PostAsJsonAsync(revokeUrl, new RevokeDelegationDto(version))).StatusCode
        );
        Assert.Equal(HttpStatusCode.Forbidden, (await unrelated.GetAsync(candidates)).StatusCode);
        Assert.Equal(
            _otherHr,
            Assert
                .Single(
                    (await approver.GetFromJsonAsync<UserDto[]>($"{candidates}?q={_otherHr:N}"))!
                )
                .Id
        );

        await SetAntiforgeryAsync(unrelated);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await unrelated.PostAsJsonAsync(complete, decision)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await unrelated.PostAsJsonAsync(delegateUrl, delegation)).StatusCode
        );
        Assert.Equal(HttpStatusCode.NotFound, (await unrelated.GetAsync(mailUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await unrelated.GetAsync(download)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await unrelated.GetAsync(preview)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await unrelated.PatchAsync(readNotice, null)).StatusCode
        );
        Assert.Equal(HttpStatusCode.Forbidden, (await inactiveStaff.GetAsync(download)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await inactiveStaff.GetAsync("/api/notifications/unread-count")).StatusCode
        );

        await SetAntiforgeryAsync(secretary);
        Assert.Equal(HttpStatusCode.OK, (await secretary.GetAsync(mailUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await secretary.GetAsync(preview)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await secretary.PostAsJsonAsync(complete, decision)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await secretary.PostAsJsonAsync(delegateUrl, delegation)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await secretary.DeleteAsync($"/api/attachments/{attachment.Id}")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await approver.PatchAsync(readNotice, null)).StatusCode
        );

        await SetAntiforgeryAsync(approver);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await approver.PatchAsync(readNotice, null)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (
                await approver.PostAsJsonAsync(delegateUrl, new { DelegateUserId = _otherHr })
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await approver.PostAsJsonAsync(delegateUrl, delegation)).StatusCode
        );
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(candidates)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await approver.PostAsJsonAsync(complete, decision)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await approver.PostAsJsonAsync(revokeUrl, new RevokeDelegationDto(version))).StatusCode
        );
        var revoked = new RevokeDelegationDto((await ReadDelegationTaskAsync()).Version);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await approver.PostAsJsonAsync(revokeUrl, revoked)).StatusCode
        );
        decision = decision with { Version = (await ReadDelegationTaskAsync()).Version };
        Assert.Equal(
            HttpStatusCode.OK,
            (await approver.PostAsJsonAsync(complete, decision)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await approver.PostAsJsonAsync(complete, decision)).StatusCode
        );
    }

    private static HttpClient Client(Uri address, Guid actor)
    {
        var client = new HttpClient { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Test-Employee", actor.ToString());
        return client;
    }

    private static async Task SetAntiforgeryAsync(HttpClient client) =>
        client.DefaultRequestHeaders.Add(
            "RequestVerificationToken",
            await client.GetStringAsync("/test-token")
        );

    // Exercise the real MVC routes and filters without requiring frontend rendering in these tests.
    private sealed class StatusOnlyViewFilter : IResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is ViewResult)
                context.Result = new OkResult();
        }

        public void OnResultExecuted(ResultExecutedContext context) { }
    }
}

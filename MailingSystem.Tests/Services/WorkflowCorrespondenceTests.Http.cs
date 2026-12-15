using System.Net;
using System.Net.Http.Json;
using MailingSystem.Controllers;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MailingSystem.Tests.Services;

public partial class WorkflowCorrespondenceTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task TaskRoutesEnforceEnvironmentAuthorizationAndAntiforgery(string environment)
    {
        await SendAsync(Message(_version));
        await using var db = OpenContext();
        var task = Assert.Single((await TaskService(db).GetPendingTasksAsync(_hr)).Items);
        var version = (await TaskService(db).GetTaskAsync(task.Id, _hr))!.Version;
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = typeof(WorkflowTasksController).Assembly.GetName().Name,
        });
        builder.Logging.ClearProviders();
        builder.Configuration["WorkflowAudit:StaffIds:0"] = _hr.ToString();
        builder.Configuration["WorkflowAudit:StaffIds:1"] = _inactiveHr.ToString();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add(new StatusOnlyViewFilter()));
        builder.Services.AddAntiforgery();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser>(services =>
        {
            var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext!;
            return new TaskActor(Guid.Parse(http.Request.Headers["X-Test-Employee"].ToString()));
        });
        builder.Services.AddScoped<AppDbContext>(_ => OpenContext());
        builder.Services.AddScoped<BpmnValidator>();
        builder.Services.AddScoped<BpmnParser>();
        builder.Services.AddScoped<IWorkflowEngine, WorkflowEngine>();
        builder.Services.AddScoped<IMailService, MailService>();
        builder.Services.AddScoped<IWorkflowTaskService, WorkflowTaskService>();
        await using var app = builder.Build();
        app.MapControllers();
        app.MapGet("/test-token", (HttpContext http, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(http).RequestToken!);
        await app.StartAsync();

        var address = new Uri(app.Urls.Single());
        using var approver = Client(address, _hr);
        using var initiator = Client(address, _sender);
        using var unrelated = Client(address, _unrelated);
        using var inactiveStaff = Client(address, _inactiveHr);
        var details = $"/WorkflowTasks/Details/{task.Id}";
        var tracking = $"/WorkflowTasks/Tracking/{task.InstanceId}";
        var audit = $"/WorkflowTasks/Audit/Instances/{task.InstanceId}";
        var complete = $"/api/workflow-tasks/{task.Id}/complete";
        var decision = new CompleteWorkflowTaskDto(WorkflowTaskOutcome.Approved, null, version);
        if (environment == "Production")
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(details)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await initiator.GetAsync(tracking)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync(audit)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.PostAsJsonAsync(complete, decision)).StatusCode);
            return;
        }

        Assert.Equal(HttpStatusCode.OK, (await approver.GetAsync(details)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await unrelated.GetAsync(details)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await initiator.GetAsync(tracking)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(tracking)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await approver.GetAsync(audit)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await initiator.GetAsync(audit)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await inactiveStaff.GetAsync(audit)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await approver.PostAsJsonAsync(complete, decision)).StatusCode);

        await SetAntiforgeryAsync(unrelated);
        Assert.Equal(HttpStatusCode.Forbidden, (await unrelated.PostAsJsonAsync(complete, decision)).StatusCode);
        await SetAntiforgeryAsync(approver);
        Assert.Equal(HttpStatusCode.OK, (await approver.PostAsJsonAsync(complete, decision)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await approver.PostAsJsonAsync(complete, decision)).StatusCode);
    }

    private static HttpClient Client(Uri address, Guid actor)
    {
        var client = new HttpClient { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Test-Employee", actor.ToString());
        return client;
    }

    private static async Task SetAntiforgeryAsync(HttpClient client) =>
        client.DefaultRequestHeaders.Add("RequestVerificationToken", await client.GetStringAsync("/test-token"));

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

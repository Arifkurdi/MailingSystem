using MailingSystem.Core.Interfaces;
using MailingSystem.Hubs;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Storage;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.MockServices;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var attachmentOptions = builder.Configuration.GetSection("AttachmentStorage").Get<AttachmentStorageOptions>()
    ?? new AttachmentStorageOptions();
attachmentOptions.ResolveAndValidate(builder.Environment.ContentRootPath,
    builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
builder.Services.AddSingleton(attachmentOptions);
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();
builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = attachmentOptions.RequestSizeLimit);

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"))
);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options
        .SetDefaultCulture("en")
        // Culture controls date and number formatting.
        .AddSupportedCultures("en", "ar")
        // UI culture selects the translated resource strings.
        .AddSupportedUICultures("en", "ar");
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

builder.Services.AddSignalR();
// Services
builder.Services.AddScoped<IUserService, UserService>();

builder.Services.AddScoped<IRoleService, RoleService>();

builder.Services.AddScoped<IOrganizationalUnitService, OrganizationalUnitService>();

builder.Services.AddScoped<IMailService, MailService>();

builder.Services.AddScoped<BpmnValidator>();

builder.Services.AddScoped<BpmnParser>();

builder.Services.AddScoped<WorkflowTaskAccess>();

builder.Services.AddScoped<IWorkflowService, WorkflowService>();

builder.Services.AddScoped<IWorkflowEngine, WorkflowEngine>();

builder.Services.AddScoped<IWorkflowTaskService, WorkflowTaskService>();

builder.Services.AddScoped<SidebarQuery>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, DevelopmentCurrentUser>();
    builder.Services.AddSingleton<IAntiforgeryAdditionalDataProvider, DevelopmentProfileAntiforgery>();
}

builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddSingleton<INotificationPublisher, SignalRNotificationPublisher>();

var app = builder.Build();
if (OperatingSystem.IsWindows())
    Directory.CreateDirectory(attachmentOptions.RootPath);
else
    Directory.CreateDirectory(attachmentOptions.RootPath,
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp => errorApp.Run(context => Results.Problem().ExecuteAsync(context)));
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Seed
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var currentUser = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

    await context.Database.MigrateAsync();
    await DatabaseSeeder.SeedAsync(context, currentUser.UserId);
}

if (app.Configuration.GetValue("HttpsRedirection:Enabled", true))
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseRequestLocalization();

app.UseAuthorization();

app.MapStaticAssets();
if (app.Environment.IsDevelopment())
{
    // Development resolves the active employee from the same profile cookie as MVC.
    app.MapHub<NotificationHub>("/hubs/notifications").AllowAnonymous();
    app.MapPost("/development/profile", DevelopmentCurrentUser.SwitchAsync)
        .WithName("SwitchDevelopmentUser");
}

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Inbox}/{id?}")
    .WithStaticAssets();

app.Run();

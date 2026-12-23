using MailingSystem.Core.Interfaces;
using MailingSystem;
using MailingSystem.Hubs;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.MockServices;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMailingSystem(builder.Configuration, builder.Environment, out var attachmentOptions);

var app = builder.Build();
if (OperatingSystem.IsWindows())
    Directory.CreateDirectory(attachmentOptions.RootPath);
else
    Directory.CreateDirectory(
        attachmentOptions.RootPath,
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
    );

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApp =>
        errorApp.Run(context => Results.Problem().ExecuteAsync(context))
    );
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

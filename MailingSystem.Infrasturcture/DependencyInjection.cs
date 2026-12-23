using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Services;
using MailingSystem.Infrastructure.Storage;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Execution;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MailingSystem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddMailingSystemInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        AttachmentStorageOptions attachmentOptions
    )
    {
        services.AddSingleton(attachmentOptions);
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IAttachmentService, AttachmentService>();

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseSqlite(configuration.GetConnectionString("DefaultConnection"))
        );

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IMailRepository, MailRepository>();
        services.AddScoped<IWorkflowRepository, WorkflowRepository>();
        services.AddScoped<IWorkflowTaskRepository, WorkflowTaskRepository>();

        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IOrganizationalUnitService, OrganizationalUnitService>();
        services.AddScoped<IMailService, MailService>();
        services.AddScoped<BpmnValidator>();
        services.AddScoped<BpmnParser>();
        services.AddScoped<WorkflowTaskAccess>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<IWorkflowEngine, WorkflowEngine>();
        services.AddScoped<IWorkflowTaskService, WorkflowTaskService>();
        services.AddScoped<SidebarQuery>();
        services.AddScoped<INotificationService, NotificationService>();

        return services;
    }
}

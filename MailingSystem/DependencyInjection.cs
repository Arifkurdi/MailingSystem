using MailingSystem.Core.Interfaces;
using MailingSystem.Hubs;
using MailingSystem.Infrastructure;
using MailingSystem.Infrastructure.Storage;
using MailingSystem.MockServices;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;

namespace MailingSystem;

public static class DependencyInjection
{
    public static IServiceCollection AddMailingSystem(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        out AttachmentStorageOptions attachmentOptions
    )
    {
        var resolvedAttachmentOptions = configuration
            .GetSection("AttachmentStorage")
            .Get<AttachmentStorageOptions>()
            ?? new AttachmentStorageOptions();
        resolvedAttachmentOptions.ResolveAndValidate(
            environment.ContentRootPath,
            environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot")
        );

        attachmentOptions = resolvedAttachmentOptions;
        services.AddMailingSystemInfrastructure(configuration, resolvedAttachmentOptions);
        services.Configure<FormOptions>(options =>
            options.MultipartBodyLengthLimit = resolvedAttachmentOptions.RequestSizeLimit
        );

        services.AddControllersWithViews();
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options
                .SetDefaultCulture("en")
                .AddSupportedCultures("en", "ar")
                .AddSupportedUICultures("en", "ar");
            options.RequestCultureProviders = [new CookieRequestCultureProvider()];
        });

        services.AddSignalR();
        services.AddSingleton<INotificationPublisher, SignalRNotificationPublisher>();

        if (environment.IsDevelopment())
        {
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUser, DevelopmentCurrentUser>();
            services.AddSingleton<
                IAntiforgeryAdditionalDataProvider,
                DevelopmentProfileAntiforgery
            >();
        }

        return services;
    }
}

using System.Security.Cryptography;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.MockServices;

public class DevelopmentCurrentUser : ICurrentUser
{
    private const string ProfileCookie = "MailingSystem.DevelopmentProfile";

    public Guid UserId { get; }

    public DevelopmentCurrentUser(
        IConfiguration configuration,
        IHttpContextAccessor accessor,
        IDataProtectionProvider dataProtection
    )
    {
        var value = configuration["DevelopmentUser:UserId"];

        if (!Guid.TryParse(value, out var userId) || userId == Guid.Empty)
        {
            throw new InvalidOperationException("Development user ID is not configured.");
        }

        UserId = userId;

        if (accessor.HttpContext?.Request.Cookies[ProfileCookie] is not { } cookie)
            return;

        try
        {
            var valueFromCookie = dataProtection.CreateProtector(ProfileCookie).Unprotect(cookie);
            if (Guid.TryParse(valueFromCookie, out var profileId))
                UserId = profileId;
        }
        catch (CryptographicException)
        {
            // Use the configured development user if the cookie has expired or cannot be read.
        }
    }

    public static async Task<IResult> SwitchAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        IDataProtectionProvider dataProtection,
        AppDbContext db
    )
    {
        if (!context.Request.HasFormContentType)
            return Results.BadRequest();

        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest();
        }

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        if (
            !Guid.TryParse(form["userId"], out var userId)
            || !await db.Users.AnyAsync(
                user => user.Id == userId && user.IsActive,
                context.RequestAborted
            )
        )
            return Results.BadRequest();

        var cookie = dataProtection.CreateProtector(ProfileCookie).Protect(userId.ToString());
        context.Response.Cookies.Append(
            ProfileCookie,
            cookie,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
            }
        );

        var redirectUrl = $"{context.Request.PathBase}/";
        if (
            context
                .Request.GetTypedHeaders()
                .Accept?.Any(header =>
                    string.Equals(
                        header.MediaType.Value,
                        "application/json",
                        StringComparison.OrdinalIgnoreCase
                    )
                ) == true
        )
            return Results.Json(new { redirectUrl, userId });

        return Results.LocalRedirect(redirectUrl);
    }
}

// Forms opened under the previous profile must be refreshed before they can submit.
internal sealed class DevelopmentProfileAntiforgery : IAntiforgeryAdditionalDataProvider
{
    public string GetAdditionalData(HttpContext context) =>
        context.RequestServices.GetRequiredService<ICurrentUser>().UserId.ToString();

    public bool ValidateAdditionalData(HttpContext context, string additionalData) =>
        additionalData == GetAdditionalData(context);
}

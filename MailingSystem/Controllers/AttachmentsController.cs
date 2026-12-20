using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Storage;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace MailingSystem.Controllers;

[ApiController]
[Route("api")]
[DevelopmentWorkflow]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AttachmentsController(
    IAttachmentService service, ICurrentUser currentUser, IStringLocalizer<SharedResource> localizer) : ControllerBase
{
    [HttpPost("mails/{mailId:guid}/attachments")]
    [Consumes("multipart/form-data")]
    [AttachmentRequestLimit]
    public Task<IActionResult> Upload(Guid mailId, [FromForm] IFormFile file, CancellationToken cancellationToken) =>
        ExecuteAsync(async () =>
        {
            if (Request.Form.Files.Count != 1)
                return Problem(detail: localizer["AttachmentSingleFile"], statusCode: StatusCodes.Status400BadRequest);

            await using var stream = file.OpenReadStream();
            var item = await service.UploadAsync(mailId, currentUser.UserId, file.FileName, stream, cancellationToken);
            return CreatedAtAction(nameof(Download), new { id = item.Id }, item);
        });

    [HttpGet("mails/{mailId:guid}/attachments")]
    public Task<IActionResult> List(Guid mailId) =>
        ExecuteAsync(async () => Ok(await service.GetByMailAsync(mailId, currentUser.UserId)));

    [HttpGet("attachments/{id:guid}/download")]
    public Task<IActionResult> Download(Guid id, CancellationToken cancellationToken) =>
        ServeAsync(id, preview: false, cancellationToken);

    [HttpGet("attachments/{id:guid}/preview")]
    public Task<IActionResult> Preview(Guid id, CancellationToken cancellationToken) =>
        ServeAsync(id, preview: true, cancellationToken);

    [HttpDelete("attachments/{id:guid}")]
    public Task<IActionResult> Delete(Guid id) => ExecuteAsync(async () =>
    {
        await service.DeleteAsync(id, currentUser.UserId);
        return NoContent();
    });

    private Task<IActionResult> ServeAsync(Guid id, bool preview, CancellationToken token) => ExecuteAsync(async () =>
    {
        var item = await service.DownloadAsync(id, currentUser.UserId, token);
        if (preview && item.ContentType is not ("image/jpeg" or "image/png" or "text/plain"))
        {
            await item.Content.DisposeAsync();
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        var contentType = preview && item.ContentType == "text/plain" ? "text/plain; charset=utf-8" : item.ContentType;
        // await Task.Delay(TimeSpan.FromSeconds(5));

        return File(item.Content, contentType, preview ? null : item.FileName, enableRangeProcessing: true);
    });

    private async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ValidationException error)
        {
            return Problem(detail: localizer[error.Message], statusCode: StatusCodes.Status400BadRequest);
        }
        catch (UnauthorizedAccessException error) when (error.Message == "Invalid or inactive employee.")
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(detail: localizer["AttachmentConflict"], statusCode: StatusCodes.Status409Conflict);
        }
    }
}

internal sealed class AttachmentRequestLimitAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
{
    // Set the request feature before antiforgery or multipart binding reads the body.
    public int Order => -900;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var limit = http.RequestServices.GetRequiredService<AttachmentStorageOptions>().RequestSizeLimit;
        if (http.Request.ContentLength > limit)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
            return;
        }

        var feature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = limit;
    }
}

using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using MailingSystem.Infrastructure.Persistence.Repositories;
using MailingSystem.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MailingSystem.Infrastructure.Services;

public sealed class AttachmentService(
    IDbContextFactory<AppDbContext> contextFactory,
    IMailService mailService,
    IFileStorage storage,
    AttachmentStorageOptions options,
    ILogger<AttachmentService> logger
) : IAttachmentService
{
    public async Task<AttachmentDto> UploadAsync(
        Guid mailId,
        Guid userId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await GetOwnedDraftAsync(context, mailId, userId, cancellationToken);
        var mediaType = AttachmentContentValidator.GetMediaType(fileName);
        await using var staged = new FileStream(
            Path.Combine(options.RootPath, $".upload-{Guid.NewGuid():N}"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose
        );
        var size = await StageAsync(content, staged, cancellationToken);
        staged.Position = 0;
        await AttachmentContentValidator.ValidateAsync(
            staged,
            fileName,
            mediaType,
            cancellationToken
        );
        staged.Position = 0;

        var attachment = new MailAttachment
        {
            MailId = mailId,
            UploadedById = userId,
            OriginalFileName = fileName,
            StorageKey = Guid.NewGuid().ToString("N"),
            ContentType = mediaType,
            SizeInBytes = size,
        };

        await storage.SaveAsync(attachment.StorageKey, staged, cancellationToken);
        var commitAttempted = false;
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(
                cancellationToken
            );
            var mail = await GetOwnedDraftAsync(context, mailId, userId, cancellationToken);
            // Owned-draft reads are untracked. Attach only the fresh version inside the transaction.
            context.Attach(mail);
            var quota = await context
                .MailAttachments.Where(item => item.MailId == mailId)
                .GroupBy(item => item.MailId)
                .Select(group => new
                {
                    Count = group.Count(),
                    Total = group.Sum(item => item.SizeInBytes),
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (quota?.Count >= options.MaxAttachmentsPerMail)
                throw new ValidationException("AttachmentCountLimit");
            if (size > options.MaxTotalSizeBytes - (quota?.Total ?? 0))
                throw new ValidationException("AttachmentTotalLimit");
            mail.Version = Guid.NewGuid();
            context.MailAttachments.Add(attachment);
            await context.SaveChangesAsync(cancellationToken);
            commitAttempted = true;
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception error)
        {
            var persisted = commitAttempted ? await VerifyCommitAsync(attachment.Id) : false;
            if (persisted == true)
                return ToDto(attachment);
            if (persisted == false)
                await storage.DeleteAsync(attachment.StorageKey);
            if (SqliteWriteConflict.IsContention(error))
                throw new DbUpdateConcurrencyException(
                    "The draft is busy. Retry the operation.",
                    error
                );
            throw;
        }
        return ToDto(attachment);
    }

    public async Task<IReadOnlyList<AttachmentDto>> GetByMailAsync(Guid mailId, Guid userId)
    {
        var mail = await mailService.GetByIdAsync(mailId, userId);
        return mail?.Attachments ?? throw new KeyNotFoundException("Correspondence not found.");
    }

    public async Task<AttachmentDownloadDto> DownloadAsync(
        Guid attachmentId,
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var attachment = await context
            .MailAttachments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == attachmentId, cancellationToken)
            ?? throw new KeyNotFoundException("Attachment not found.");
        var mail = await mailService.GetByIdAsync(attachment.MailId, userId);
        if (mail is null || !mail.Attachments.Any(item => item.Id == attachmentId))
            throw new KeyNotFoundException("Attachment not found.");

        try
        {
            var content = await storage.OpenReadAsync(attachment.StorageKey, cancellationToken);
            return new AttachmentDownloadDto(
                content,
                attachment.OriginalFileName,
                attachment.ContentType
            );
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            logger.LogError(
                error,
                "Missing physical file for attachment {AttachmentId}",
                attachmentId
            );
            throw new KeyNotFoundException("Attachment file unavailable.", error);
        }
    }

    public async Task DeleteAsync(Guid attachmentId, Guid userId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        string storageKey;
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var attachment = await context.MailAttachments.SingleOrDefaultAsync(item =>
                item.Id == attachmentId
            ) ?? throw new KeyNotFoundException("Attachment not found.");
            var mail = await GetOwnedDraftAsync(
                context,
                attachment.MailId,
                userId,
                CancellationToken.None
            );
            context.Attach(mail);
            mail.Version = Guid.NewGuid();
            storageKey = attachment.StorageKey;
            context.MailAttachments.Remove(attachment);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException(
                "The draft is busy. Retry the operation.",
                error
            );
        }
        await storage.DeleteAsync(storageKey);
    }

    private async Task<long> StageAsync(Stream source, Stream staged, CancellationToken token)
    {
        var buffer = new byte[81920];
        long size = 0;
        int count;
        while ((count = await source.ReadAsync(buffer, token)) != 0)
        {
            if (count > options.MaxFileSizeBytes - size)
                throw new ValidationException("AttachmentFileLimit");
            await staged.WriteAsync(buffer.AsMemory(0, count), token);
            size += count;
        }
        if (size == 0)
            throw new ValidationException("AttachmentEmpty");
        return size;
    }

    private async Task<bool?> VerifyCommitAsync(Guid id)
    {
        try
        {
            await using var verification = await contextFactory.CreateDbContextAsync();
            return await verification.MailAttachments.AnyAsync(item => item.Id == id);
        }
        catch (Exception error)
        {
            logger.LogError(error, "Could not verify the commit for attachment {AttachmentId}", id);
            return null;
        }
    }

    private static async Task<Mail> GetOwnedDraftAsync(
        AppDbContext context,
        Guid mailId,
        Guid userId,
        CancellationToken token
    )
    {
        if (!await context.Users.AnyAsync(user => user.Id == userId && user.IsActive, token))
            throw new UnauthorizedAccessException("Invalid or inactive employee.");

        return await context
            .Mails.AsNoTracking()
            .SingleOrDefaultAsync(
                mail =>
                    mail.Id == mailId && mail.SenderId == userId && mail.Status == MailStatus.Draft,
                token
            )
            ?? throw new KeyNotFoundException("Draft not found.");
    }

    private static AttachmentDto ToDto(MailAttachment item) =>
        new(item.Id, item.OriginalFileName, item.ContentType, item.SizeInBytes, item.UploadedAt);
}

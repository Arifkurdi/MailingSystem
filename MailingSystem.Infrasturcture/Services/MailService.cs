using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class MailService : IMailService
{
    private readonly IMailRepository _mailRepository;
    private readonly IWorkflowEngine _workflowEngine;

    private readonly INotificationService _notificationService;

    private readonly IFileStorage? _fileStorage;

    public MailService(
        IMailRepository mailRepository,
        IWorkflowEngine workflowEngine,
        INotificationService notificationService,
        IFileStorage? fileStorage = null
    )
    {
        _workflowEngine = workflowEngine;
        _notificationService = notificationService;
        _fileStorage = fileStorage;
        _mailRepository = mailRepository;
    }

    public async Task<Guid> CreateDraftAsync(Guid senderId, ComposeMailDto dto)
    {
        await ValidateSenderAsync(senderId);
        await ValidateComposeAsync(dto, sending: false);

        var mail = new Mail
        {
            SenderId = senderId,
            Title = dto.Title.Trim(),
            Subject = dto.Subject.Trim(),
            Body = dto.Body,
            Status = MailStatus.Draft,
            SelectedWorkflowVersionId = dto.WorkflowVersionId,
        };

        _mailRepository.Add(mail);
        SetRecipients(mail, dto);

        await _mailRepository.SaveChangesAsync();

        return mail.Id;
    }

    public async Task UpdateDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto)
    {
        await ValidateSenderAsync(senderId);

        var mail = await GetOwnedDraftAsync(mailId, senderId);

        await ValidateComposeAsync(dto, sending: false);

        mail.Title = dto.Title.Trim();
        mail.Subject = dto.Subject.Trim();
        mail.Body = dto.Body;
        mail.SelectedWorkflowVersionId = dto.WorkflowVersionId;
        mail.Version = Guid.NewGuid();

        SetRecipients(mail, dto);

        await _mailRepository.SaveChangesAsync();
    }

    public Task<Guid> SendAsync(Guid senderId, ComposeMailDto dto) =>
        SubmitAsync(null, senderId, dto);

    public async Task SendDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto)
    {
        await SubmitAsync(mailId, senderId, dto);
    }

    private async Task<Guid> SubmitAsync(Guid? draftId, Guid senderId, ComposeMailDto dto)
    {
        try
        {
            using var transaction = await _mailRepository.BeginTransactionAsync();
            await ValidateSenderAsync(senderId);
            var mail = draftId is Guid id
                ? await GetOwnedDraftAsync(id, senderId)
                : new Mail { SenderId = senderId };
            await ValidateComposeAsync(dto, sending: true);

            mail.Title = dto.Title.Trim();
            mail.Subject = dto.Subject.Trim();
            mail.Body = dto.Body;
            mail.SelectedWorkflowVersionId = dto.WorkflowVersionId;
            mail.Status = MailStatus.Sent;
            mail.SentAt = DateTime.UtcNow;
            mail.Version = Guid.NewGuid();
            if (draftId is null)
                _mailRepository.Add(mail);
            SetRecipients(mail, dto);

            AddMailNotifications(mail);
            await _mailRepository.SaveChangesAsync();

            if (mail.SelectedWorkflowVersionId is Guid selectedVersionId)
                await _workflowEngine.StartAsync(
                    senderId,
                    new StartWorkflowDto(mail.Id, selectedVersionId)
                );

            await _mailRepository.CommitAsync(transaction);
            await _notificationService.PublishCommittedAsync();
            return mail.Id;
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException(
                "The correspondence is busy. Retry the operation.",
                error
            );
        }
        finally
        {
            _notificationService.ClearPending();
        }
    }

    public async Task DeleteDraftAsync(Guid mailId, Guid senderId)
    {
        List<string> keys;
        try
        {
            using var transaction = await _mailRepository.BeginTransactionAsync();
            await ValidateSenderAsync(senderId);
            var mail = await GetOwnedDraftAsync(mailId, senderId);
            keys = await _mailRepository.GetAttachmentKeysAsync(mailId);
            _mailRepository.Remove(mail);
            await _mailRepository.SaveChangesAsync();
            await _mailRepository.CommitAsync(transaction);
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException(
                "The draft is busy. Retry the operation.",
                error
            );
        }

        if (_fileStorage is not null)
            foreach (var key in keys)
                await _fileStorage.DeleteAsync(key);
    }

    public async Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId)
    {
        if (!await _mailRepository.IsActiveUserAsync(userId))
            throw new UnauthorizedAccessException("Invalid or inactive employee.");
        return await _mailRepository.GetByIdAsync(mailId, userId);
    }

    private async Task<Mail> GetOwnedDraftAsync(Guid mailId, Guid senderId)
    {
        var mail = await _mailRepository.GetOwnedDraftAsync(mailId, senderId);

        return mail ?? throw new KeyNotFoundException("Draft not found.");
    }

    private async Task ValidateSenderAsync(Guid senderId)
    {
        var exists = await _mailRepository.IsActiveUserAsync(senderId);

        if (!exists)
        {
            throw new UnauthorizedAccessException("Invalid or inactive sender.");
        }
    }

    private async Task ValidateComposeAsync(ComposeMailDto dto, bool sending)
    {
        if (
            dto.Title is null
            || dto.Subject is null
            || dto.Body is null
            || dto.To is null
            || dto.Cc is null
        )
        {
            throw new ValidationException("Invalid message data.");
        }

        if (dto.Subject.Trim().Length > 500)
        {
            throw new ValidationException("Subject cannot exceed 500 characters.");
        }

        if (dto.WorkflowVersionId is Guid versionId)
        {
            if (
                versionId == Guid.Empty
                || !await _mailRepository.WorkflowVersionExistsAsync(versionId)
            )
                throw new ValidationException("Select an existing workflow version.");

            if (dto.To.Count > 0 || dto.Cc.Count > 0)
                throw new ValidationException(
                    "Workflow correspondence cannot have manual recipients."
                );
        }

        if (dto.To.Intersect(dto.Cc).Any())
        {
            throw new ValidationException("A recipient cannot appear in both To and CC.");
        }

        if (sending)
        {
            if (string.IsNullOrWhiteSpace(dto.Subject))
            {
                throw new ValidationException("Subject is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.Body))
            {
                throw new ValidationException("Message body is required.");
            }

            if (dto.WorkflowVersionId is null && dto.To.Count == 0)
            {
                throw new ValidationException("At least one To recipient is required.");
            }
        }

        var recipientIds = dto.To.Concat(dto.Cc).Distinct().ToList();

        var validCount = await _mailRepository.CountActiveUsersAsync(recipientIds);

        if (validCount != recipientIds.Count)
        {
            throw new ValidationException("One or more recipients are invalid or inactive.");
        }
    }

    private void SetRecipients(Mail mail, ComposeMailDto dto)
    {
        var desired = dto.To.Distinct().ToDictionary(id => id, _ => RecipientType.To);

        foreach (var id in dto.Cc.Distinct())
        {
            desired.Add(id, RecipientType.Cc);
        }

        foreach (var existing in mail.Recipients.ToList())
        {
            if (desired.TryGetValue(existing.UserId, out var type))
            {
                existing.Type = type;

                desired.Remove(existing.UserId);
            }
            else
            {
                mail.Recipients.Remove(existing);
            }
        }

        foreach (var recipient in desired)
        {
            _mailRepository.AddRecipient(
                new MailRecipient
                {
                    MailId = mail.Id,
                    UserId = recipient.Key,
                    Type = recipient.Value,
                }
            );
        }
    }

    public async Task<PagedResult<MailListItemDto>> GetMailboxAsync(
        Guid userId,
        MailboxQueryDto request
    )
    {
        await ValidateSenderAsync(userId);

        if (request.Page < 1 || request.PageSize < 1 || request.PageSize > 100)
        {
            throw new ValidationException("Invalid pagination parameters.");
        }

        return await _mailRepository.GetMailboxAsync(userId, request);
    }

    private async Task<MailRecipient> GetOwnedRecipientAsync(Guid mailId, Guid userId)
    {
        var recipient = await _mailRepository.GetOwnedRecipientAsync(mailId, userId);

        return recipient ?? throw new KeyNotFoundException("Message not found.");
    }

    public async Task SetReadStatusAsync(Guid mailId, Guid userId, bool isRead)
    {
        await ValidateSenderAsync(userId);

        var recipient = await GetOwnedRecipientAsync(mailId, userId);

        recipient.ReadAt = isRead ? recipient.ReadAt ?? DateTime.UtcNow : null;

        await _mailRepository.SaveChangesAsync();
    }

    public Task ArchiveAsync(Guid mailId, Guid userId, MailboxSide side)
    {
        return SetArchiveStatusAsync(mailId, userId, side, true);
    }

    public Task RestoreAsync(Guid mailId, Guid userId, MailboxSide side)
    {
        return SetArchiveStatusAsync(mailId, userId, side, false);
    }

    private async Task SetArchiveStatusAsync(
        Guid mailId,
        Guid userId,
        MailboxSide side,
        bool isArchived
    )
    {
        await ValidateSenderAsync(userId);

        switch (side)
        {
            case MailboxSide.Sender:

                var mail = await _mailRepository.GetMailAsync(mailId, userId);

                if (mail is null)
                {
                    throw new KeyNotFoundException("Message not found.");
                }

                mail.SenderArchivedAt = isArchived
                    ? mail.SenderArchivedAt ?? DateTime.UtcNow
                    : null;

                mail.Version = Guid.NewGuid();

                break;

            case MailboxSide.Recipient:

                var recipient = await GetOwnedRecipientAsync(mailId, userId);

                recipient.ArchivedAt = isArchived ? recipient.ArchivedAt ?? DateTime.UtcNow : null;

                break;

            default:
                throw new ValidationException("Invalid mailbox side.");
        }

        await _mailRepository.SaveChangesAsync();
    }

    public async Task<int> GetUnreadCountAsync(Guid userId)
    {
        await ValidateSenderAsync(userId);
        return await _mailRepository.GetUnreadCountAsync(userId);
    }

    private void AddMailNotifications(Mail mail)
    {
        var notifications = mail
            .Recipients.Select(r => r.UserId)
            .Distinct()
            .Where(userId => userId != mail.SenderId)
            .Select(userId => new Notification
            {
                UserId = userId,
                ActorId = mail.SenderId,
                Type = NotificationType.MailReceived,
                MailId = mail.Id,
                Subject = mail.Subject,
            });

        _notificationService.AddNotifications(notifications);
    }
}

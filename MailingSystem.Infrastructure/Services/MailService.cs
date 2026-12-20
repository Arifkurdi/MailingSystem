using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class MailService : IMailService
{
    private readonly AppDbContext _context;
    private readonly IWorkflowEngine _workflowEngine;

    private readonly INotificationService _notificationService;

    private readonly IFileStorage? _fileStorage;
    private readonly WorkflowTaskAccess _taskAccess;

    public MailService(AppDbContext context, IWorkflowEngine workflowEngine, INotificationService? notificationService = null,
        IFileStorage? fileStorage = null, WorkflowTaskAccess? taskAccess = null)
    {
        _context = context;
        _workflowEngine = workflowEngine;
        _notificationService = notificationService ?? new NotificationService(context);
        _fileStorage = fileStorage;
        _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);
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

        _context.Mails.Add(mail);
        SetRecipients(mail, dto);

        await _context.SaveChangesAsync();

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

        await _context.SaveChangesAsync();
    }

    public Task<Guid> SendAsync(Guid senderId, ComposeMailDto dto) => SubmitAsync(null, senderId, dto);

    public async Task SendDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto)
    {
        await SubmitAsync(mailId, senderId, dto);
    }

    private async Task<Guid> SubmitAsync(Guid? draftId, Guid senderId, ComposeMailDto dto)
    {
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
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
                _context.Mails.Add(mail);
            SetRecipients(mail, dto);

            AddMailNotifications(mail);
            await _context.SaveChangesAsync();

            if (mail.SelectedWorkflowVersionId is Guid selectedVersionId)
                await _workflowEngine.StartAsync(senderId, new StartWorkflowDto(mail.Id, selectedVersionId));

            await transaction.CommitAsync();
            await _notificationService.PublishCommittedAsync();
            return mail.Id;
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException("The correspondence is busy. Retry the operation.", error);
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
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await ValidateSenderAsync(senderId);
            var mail = await GetOwnedDraftAsync(mailId, senderId);
            keys = await _context.MailAttachments.Where(item => item.MailId == mailId)
                .Select(item => item.StorageKey).ToListAsync();
            _context.Mails.Remove(mail);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception error) when (SqliteWriteConflict.IsContention(error))
        {
            throw new DbUpdateConcurrencyException("The draft is busy. Retry the operation.", error);
        }

        if (_fileStorage is not null)
            foreach (var key in keys)
                await _fileStorage.DeleteAsync(key);
    }

    public async Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId)
    {
        if (!await _context.Users.AnyAsync(user => user.Id == userId && user.IsActive))
            throw new UnauthorizedAccessException("Invalid or inactive employee.");

        var query =
            from m in VisibleCorrespondence(_context, _taskAccess, userId)
            join execution in _context.WorkflowInstances.AsNoTracking() on m.Id equals execution.MailId into executions
            from workflow in executions.DefaultIfEmpty()
            where m.Id == mailId
            select new MailDetailsDto(
                m.Id,
                m.Title,
                m.Subject,
                m.Body,
                m.SenderId,
                m.Sender.FullName,
                m.Status,
                m.CreatedAt,
                m.SentAt,
                m.Recipients.Select(r => new MailRecipientDto(
                        r.UserId,
                        r.User.FullName,
                        r.User.Email,
                        r.Type
                    ))
                    .ToList()
            )
            {
                SelectedWorkflowVersionId = m.SelectedWorkflowVersionId,
                Attachments = m.Attachments.OrderBy(item => item.UploadedAt).ThenBy(item => item.Id)
                    .Select(item => new AttachmentDto(item.Id, item.OriginalFileName, item.ContentType,
                        item.SizeInBytes, item.UploadedAt)).ToList(),
                Workflow = workflow == null ? null : new WorkflowSummaryDto(
                    workflow.Id,
                    workflow.WorkflowVersion.WorkflowDefinition.Name,
                    workflow.WorkflowVersion.VersionNumber,
                    workflow.Status,
                    workflow.Tasks.Where(task => task.Status == WorkflowTaskStatus.Pending &&
                            task.BpmnElementId == workflow.CurrentNodeId)
                        .Select(task => task.Name).FirstOrDefault(),
                    workflow.StartedAt,
                    workflow.CompletedAt
                )
                { CanTrack = workflow.StartedById == userId },
                IsRead = !m.Recipients.Any(r => r.UserId == userId && r.ReadAt == null),
                IsSenderArchived = m.SenderId == userId && m.SenderArchivedAt != null,
                IsRecipientArchived = m.Recipients.Any(r => r.UserId == userId && r.ArchivedAt != null),
            };
        // Keep the authorization predicate and both collections on one SQLite read snapshot.
        return await query.AsSingleQuery().SingleOrDefaultAsync();
    }

    internal static IQueryable<Mail> VisibleCorrespondence(AppDbContext context, WorkflowTaskAccess access, Guid userId)
    {
        var tasks = access.GetVisibleTasks(userId);
        return context.Mails.AsNoTracking().Where(mail =>
            mail.SenderId == userId || (mail.Status == MailStatus.Sent &&
                (mail.Recipients.Any(recipient => recipient.UserId == userId) ||
                 tasks.Any(task => task.WorkflowInstance.MailId == mail.Id))));
    }

    private async Task<Mail> GetOwnedDraftAsync(Guid mailId, Guid senderId)
    {
        var mail = await _context
            .Mails.Include(m => m.Recipients)
            .FirstOrDefaultAsync(m =>
                m.Id == mailId && m.SenderId == senderId && m.Status == MailStatus.Draft
            );

        return mail ?? throw new KeyNotFoundException("Draft not found.");
    }

    private async Task ValidateSenderAsync(Guid senderId)
    {
        var exists = await _context.Users.AnyAsync(u => u.Id == senderId && u.IsActive);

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
            if (versionId == Guid.Empty || !await _context.WorkflowVersions.AnyAsync(version => version.Id == versionId))
                throw new ValidationException("Select an existing workflow version.");

            if (dto.To.Count > 0 || dto.Cc.Count > 0)
                throw new ValidationException("Workflow correspondence cannot have manual recipients.");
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

        var validCount = await _context.Users.CountAsync(u =>
            recipientIds.Contains(u.Id) && u.IsActive
        );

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

                _context.MailRecipients.Remove(existing);
            }
        }

        foreach (var recipient in desired)
        {
            _context.MailRecipients.Add(
                new MailRecipient
                {
                    MailId = mail.Id,
                    UserId = recipient.Key,
                    Type = recipient.Value,
                }
            );
        }
    }

    private IQueryable<Mail> BuildMailboxQuery(Guid userId, MailFolder folder)
    {
        var query = _context.Mails.AsNoTracking();

        return folder switch
        {
            MailFolder.Inbox => query.Where(m =>
                m.Status == MailStatus.Sent
                && m.Recipients.Any(r => r.UserId == userId && r.ArchivedAt == null)
            ),

            MailFolder.Sent => query.Where(m =>
                m.SenderId == userId && m.Status == MailStatus.Sent && m.SenderArchivedAt == null
            ),

            MailFolder.Drafts => query.Where(m =>
                m.SenderId == userId && m.Status == MailStatus.Draft
            ),

            MailFolder.Archive => query.Where(m =>
                m.Status == MailStatus.Sent
                && (
                    (m.SenderId == userId && m.SenderArchivedAt != null)
                    || m.Recipients.Any(r => r.UserId == userId && r.ArchivedAt != null)
                )
            ),

            _ => throw new ValidationException("Invalid mailbox folder."),
        };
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

        var query = BuildMailboxQuery(userId, request.Folder);
        var archiveFolder = request.Folder == MailFolder.Archive;

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();

            query = query.Where(m =>
                m.Subject.Contains(term)
                || m.Sender.FullName.Contains(term)
                || m.Recipients.Any(r => r.User.FullName.Contains(term))
            );
        }

        if (request.UnreadOnly)
        {
            query = query.Where(m =>
                m.Status == MailStatus.Sent
                && m.Recipients.Any(r =>
                    r.UserId == userId && r.ReadAt == null && (!archiveFolder || r.ArchivedAt != null)
                )
            );
        }

        var totalCount = await query.CountAsync();

        var page =
            totalCount == 0
                ? 1
                : Math.Min(request.Page, (int)Math.Ceiling((double)totalCount / request.PageSize));

        var rows = await query
            .OrderByDescending(m => m.SentAt ?? m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(m => new
            {
                m.Id,
                m.Subject,
                SenderName = m.Sender.FullName,
                RecipientNames = m.Recipients.OrderBy(r => r.Type).ThenBy(r => r.User.FullName).ThenBy(r => r.UserId)
                    .Select(r => r.User.FullName).ToList(),
                m.CreatedAt,
                m.SentAt,

                IsRead = !m.Recipients.Any(r =>
                    r.UserId == userId && r.ReadAt == null && (!archiveFolder || r.ArchivedAt != null)
                ),

                IsSenderArchived = m.SenderId == userId && m.SenderArchivedAt != null,

                IsRecipientArchived = m.Recipients.Any(r =>
                    r.UserId == userId && r.ArchivedAt != null
                ),
            })
            .ToListAsync();

        var items = rows.Select(m => new MailListItemDto(
                m.Id,
                m.Subject,
                m.SenderName,
                string.Join(", ", m.RecipientNames),
                m.CreatedAt,
                m.SentAt,
                m.IsRead,
                m.IsSenderArchived,
                m.IsRecipientArchived
            )
        { RecipientDisplayNames = m.RecipientNames })
            .ToList();

        return new PagedResult<MailListItemDto>(items, totalCount, page, request.PageSize);
    }

    private async Task<MailRecipient> GetOwnedRecipientAsync(Guid mailId, Guid userId)
    {
        var recipient = await _context.MailRecipients.FirstOrDefaultAsync(r =>
            r.MailId == mailId && r.UserId == userId && r.Mail.Status == MailStatus.Sent
        );

        return recipient ?? throw new KeyNotFoundException("Message not found.");
    }

    public async Task SetReadStatusAsync(Guid mailId, Guid userId, bool isRead)
    {
        await ValidateSenderAsync(userId);

        var recipient = await GetOwnedRecipientAsync(mailId, userId);

        recipient.ReadAt = isRead ? recipient.ReadAt ?? DateTime.UtcNow : null;

        await _context.SaveChangesAsync();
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

                var mail = await _context.Mails.FirstOrDefaultAsync(m =>
                    m.Id == mailId && m.SenderId == userId && m.Status == MailStatus.Sent
                );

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

        await _context.SaveChangesAsync();
    }

    public async Task<int> GetUnreadCountAsync(Guid userId)
    {
        await ValidateSenderAsync(userId);
        return await UnreadInboxRecipients(_context, userId).CountAsync();
    }

    internal static IQueryable<MailRecipient> UnreadInboxRecipients(AppDbContext context, Guid userId) =>
        context.MailRecipients.Where(r =>
            r.UserId == userId
            && r.Mail.Status == MailStatus.Sent
            && r.ReadAt == null
            && r.ArchivedAt == null
        );

    private void AddMailNotifications(Mail mail)
    {
        var notifications = mail.Recipients
            .Select(r => r.UserId)
            .Distinct()
            .Where(userId => userId != mail.SenderId)
            .Select(userId => new Notification
            {
                UserId = userId,
                ActorId = mail.SenderId,
                Type = NotificationType.MailReceived,
                MailId = mail.Id,
                Subject = mail.Subject
            });

        _notificationService.AddNotifications(
            notifications);
    }

}

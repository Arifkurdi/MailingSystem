using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Workflows;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence.Repositories;

public class MailRepository(AppDbContext context, WorkflowTaskAccess taskAccess) : IMailRepository
{
    internal static IQueryable<Mail> VisibleCorrespondence(
        AppDbContext context,
        WorkflowTaskAccess access,
        Guid userId
    )
    {
        var tasks = access.GetVisibleTasks(userId);
        return context
            .Mails.AsNoTracking()
            .Where(mail =>
                mail.SenderId == userId
                || (
                    mail.Status == MailStatus.Sent
                    && (
                        mail.Recipients.Any(r => r.UserId == userId)
                        || tasks.Any(task => task.WorkflowInstance.MailId == mail.Id)
                    )
                )
            );
    }

    public Task<bool> WorkflowVersionExistsAsync(Guid versionId) =>
        context.WorkflowVersions.AnyAsync(v => v.Id == versionId);

    public Task<int> CountActiveUsersAsync(IReadOnlyCollection<Guid> userIds) =>
        context.Users.CountAsync(u => userIds.Contains(u.Id) && u.IsActive);

    public Task<Mail?> GetOwnedDraftAsync(Guid mailId, Guid senderId) =>
        context
            .Mails.Include(m => m.Recipients)
            .FirstOrDefaultAsync(m =>
                m.Id == mailId && m.SenderId == senderId && m.Status == MailStatus.Draft
            );

    public Task<Mail?> GetMailAsync(Guid mailId, Guid senderId) =>
        context.Mails.FirstOrDefaultAsync(m =>
            m.Id == mailId && m.SenderId == senderId && m.Status == MailStatus.Sent
        );

    public Task<MailRecipient?> GetOwnedRecipientAsync(Guid mailId, Guid userId) =>
        context.MailRecipients.FirstOrDefaultAsync(r =>
            r.MailId == mailId && r.UserId == userId && r.Mail.Status == MailStatus.Sent
        );

    public Task<List<string>> GetAttachmentKeysAsync(Guid mailId) =>
        context
            .MailAttachments.Where(a => a.MailId == mailId)
            .Select(a => a.StorageKey)
            .ToListAsync();

    public Task<bool> IsActiveUserAsync(Guid userId) =>
        context.Users.AnyAsync(u => u.Id == userId && u.IsActive);

    public async Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId)
    {
        var visibleTasks = taskAccess.GetVisibleTasks(userId);
        var mails = context
            .Mails.AsNoTracking()
            .Where(m =>
                m.SenderId == userId
                || (
                    m.Status == MailStatus.Sent
                    && (
                        m.Recipients.Any(r => r.UserId == userId)
                        || visibleTasks.Any(t => t.WorkflowInstance.MailId == m.Id)
                    )
                )
            );
        var query =
            from m in mails
            join e in context.WorkflowInstances.AsNoTracking()
                on m.Id equals e.MailId
                into executions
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
                Attachments = m
                    .Attachments.OrderBy(a => a.UploadedAt)
                    .ThenBy(a => a.Id)
                    .Select(a => new AttachmentDto(
                        a.Id,
                        a.OriginalFileName,
                        a.ContentType,
                        a.SizeInBytes,
                        a.UploadedAt
                    ))
                    .ToList(),
                Workflow =
                    workflow == null
                        ? null
                        : new WorkflowSummaryDto(
                            workflow.Id,
                            workflow.WorkflowVersion.WorkflowDefinition.Name,
                            workflow.WorkflowVersion.VersionNumber,
                            workflow.Status,
                            workflow
                                .Tasks.Where(t =>
                                    t.Status == WorkflowTaskStatus.Pending
                                    && t.BpmnElementId == workflow.CurrentNodeId
                                )
                                .Select(t => t.Name)
                                .FirstOrDefault(),
                            workflow.StartedAt,
                            workflow.CompletedAt
                        )
                        {
                            CanTrack = workflow.StartedById == userId,
                        },
                IsRead = !m.Recipients.Any(r => r.UserId == userId && r.ReadAt == null),
                IsSenderArchived = m.SenderId == userId && m.SenderArchivedAt != null,
                IsRecipientArchived = m.Recipients.Any(r =>
                    r.UserId == userId && r.ArchivedAt != null
                ),
            };
        return await query.AsSingleQuery().SingleOrDefaultAsync();
    }

    private IQueryable<Mail> Mailbox(Guid userId, MailFolder folder) =>
        folder switch
        {
            MailFolder.Inbox => context
                .Mails.AsNoTracking()
                .Where(m =>
                    m.Status == MailStatus.Sent
                    && m.Recipients.Any(r => r.UserId == userId && r.ArchivedAt == null)
                ),
            MailFolder.Sent => context
                .Mails.AsNoTracking()
                .Where(m =>
                    m.SenderId == userId
                    && m.Status == MailStatus.Sent
                    && m.SenderArchivedAt == null
                ),
            MailFolder.Drafts => context
                .Mails.AsNoTracking()
                .Where(m => m.SenderId == userId && m.Status == MailStatus.Draft),
            MailFolder.Archive => context
                .Mails.AsNoTracking()
                .Where(m =>
                    m.Status == MailStatus.Sent
                    && (
                        (m.SenderId == userId && m.SenderArchivedAt != null)
                        || m.Recipients.Any(r => r.UserId == userId && r.ArchivedAt != null)
                    )
                ),
            _ => throw new System.ComponentModel.DataAnnotations.ValidationException(
                "Invalid mailbox folder."
            ),
        };

    public async Task<PagedResult<MailListItemDto>> GetMailboxAsync(
        Guid userId,
        MailboxQueryDto request
    )
    {
        var archive = request.Folder == MailFolder.Archive;
        var query = Mailbox(userId, request.Folder);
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
            query = query.Where(m =>
                m.Status == MailStatus.Sent
                && m.Recipients.Any(r =>
                    r.UserId == userId && r.ReadAt == null && (!archive || r.ArchivedAt != null)
                )
            );
        var count = await query.CountAsync();
        var page =
            count == 0
                ? 1
                : Math.Min(request.Page, (int)Math.Ceiling((double)count / request.PageSize));
        var rows = await query
            .OrderByDescending(m => m.SentAt ?? m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(m => new
            {
                m.Id,
                m.Subject,
                Sender = m.Sender.FullName,
                Names = m
                    .Recipients.OrderBy(r => r.Type)
                    .ThenBy(r => r.User.FullName)
                    .ThenBy(r => r.UserId)
                    .Select(r => r.User.FullName)
                    .ToList(),
                m.CreatedAt,
                m.SentAt,
                IsRead = !m.Recipients.Any(r =>
                    r.UserId == userId && r.ReadAt == null && (!archive || r.ArchivedAt != null)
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
                m.Sender,
                string.Join(", ", m.Names),
                m.CreatedAt,
                m.SentAt,
                m.IsRead,
                m.IsSenderArchived,
                m.IsRecipientArchived
            )
            {
                RecipientDisplayNames = m.Names,
            })
            .ToList();
        return new PagedResult<MailListItemDto>(items, count, page, request.PageSize);
    }

    public Task<int> GetUnreadCountAsync(Guid userId) =>
        context.MailRecipients.CountAsync(r =>
            r.UserId == userId
            && r.Mail.Status == MailStatus.Sent
            && r.ReadAt == null
            && r.ArchivedAt == null
        );

    public void Add(Mail mail) => context.Mails.Add(mail);

    public void Remove(Mail mail) => context.Mails.Remove(mail);

    public void AddRecipient(MailRecipient recipient) => context.MailRecipients.Add(recipient);

    public Task SaveChangesAsync() => context.SaveChangesAsync();

    public async Task<IDisposable> BeginTransactionAsync() =>
        await context.Database.BeginTransactionAsync();

    public Task CommitAsync(IDisposable transaction) =>
        ((Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)transaction).CommitAsync();
}

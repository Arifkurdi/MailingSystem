using MailingSystem.Core.Constants;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(AppDbContext context, Guid developmentUserId)
    {
        await SeedDirectoryAsync(context, developmentUserId);
        await SeedRolesAsync(context);
        await SeedMailAsync(context);
        await SeedMockMailboxAsync(context, developmentUserId);
    }

    private static async Task SeedDirectoryAsync(AppDbContext context, Guid developmentUserId)
    {
        if (await context.OrganizationalUnits.AnyAsync() || await context.Users.AnyAsync())
            return;

        var headOffice = new OrganizationalUnit { Name = "الإدارة العامة" };

        var hr = new OrganizationalUnit { Name = "الموارد البشرية", ParentId = headOffice.Id };

        var it = new OrganizationalUnit { Name = "تقنية المعلومات", ParentId = headOffice.Id };

        var finance = new OrganizationalUnit { Name = "الإدارة المالية", ParentId = headOffice.Id };

        context.OrganizationalUnits.AddRange(headOffice, hr, it, finance);

        var developmentUser = CreateUser("أحمد محمد", "hr.manager@example.com", hr.Id);
        developmentUser.Id = developmentUserId;

        context.Users.AddRange(
            developmentUser,
            CreateUser("محمد علي", "hr.officer@example.com", hr.Id),
            CreateUser("عمر حسن", "it.manager@example.com", it.Id),
            CreateUser("خالد إبراهيم", "developer@example.com", it.Id),
            CreateUser("علي عثمان", "finance.manager@example.com", finance.Id),
            CreateUser("حسن أحمد", "accountant@example.com", finance.Id)
        );

        await context.SaveChangesAsync();
    }

    private static async Task SeedRolesAsync(AppDbContext context)
    {
        var definitions = new[]
        {
            new Role { Name = "مدير الإدارة", Code = RoleCodes.Manager },
            new Role { Name = "سكرتير الإدارة", Code = RoleCodes.Secretary },
            new Role { Name = "محاسب", Code = "ACCOUNTANT" },
            new Role { Name = "مراجع", Code = "AUDITOR" },
            new Role { Name = "مهندس برمجيات", Code = "SOFTWARE_ENGINEER" },
            new Role { Name = "موظف موارد بشرية", Code = "HR_OFFICER" },
        };
        var memberships = new (string Email, string Code)[]
        {
            ("hr.manager@example.com", RoleCodes.Manager),
            ("it.manager@example.com", RoleCodes.Manager),
            ("finance.manager@example.com", RoleCodes.Manager),
            ("finance.manager@example.com", "ACCOUNTANT"),
            ("accountant@example.com", "ACCOUNTANT"),
            ("developer@example.com", "SOFTWARE_ENGINEER"),
            ("hr.officer@example.com", "HR_OFFICER"),
        };

        await using var transaction = await context.Database.BeginTransactionAsync();
        var codes = definitions.Select(role => role.Code).ToArray();
        var roles = await context
            .Roles.Where(role => codes.Contains(role.Code))
            .ToDictionaryAsync(role => role.Code, role => role.Id);

        foreach (var role in definitions)
        {
            if (roles.TryAdd(role.Code, role.Id))
                context.Roles.Add(role);
        }

        var emails = memberships.Select(membership => membership.Email).Distinct().ToArray();
        var users = await context
            .Users.Where(user => emails.Contains(user.Email))
            .ToDictionaryAsync(user => user.Email, user => user.Id);
        var userIds = users.Values.ToArray();
        var existingMemberships = (
            await context
                .UserRoles.Where(membership => userIds.Contains(membership.UserId))
                .Select(membership => new { membership.UserId, membership.RoleId })
                .ToListAsync()
        )
            .Select(membership => (membership.UserId, membership.RoleId))
            .ToHashSet();

        foreach (var (email, code) in memberships)
        {
            var roleId = roles[code];
            if (
                users.TryGetValue(email, out var userId)
                && existingMemberships.Add((userId, roleId))
            )
                context.UserRoles.Add(new UserRole { UserId = userId, RoleId = roleId });
        }

        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static async Task SeedMailAsync(AppDbContext context)
    {
        var samples = new (Guid Id, string From, string To, string Subject, string Body)[]
        {
            (
                new("e0d6d81e-5431-4d76-988b-5471b328a239"),
                "developer@example.com",
                "hr.manager@example.com",
                "تحديث بيئة الاختبار",
                "تم تجهيز بيئة الاختبار. يمكنك تجربة إرسال الرسائل واستلامها."
            ),
            (
                new("d0990e3a-245b-4253-8379-be6186a157ea"),
                "hr.manager@example.com",
                "developer@example.com",
                "مراجعة البريد الداخلي",
                "يرجى مراجعة صندوق الوارد وإرسال ملاحظاتك حول تجربة المراسلات."
            ),
            (
                new("0948b839-7e69-4328-9d45-478585d1d98a"),
                "hr.officer@example.com",
                "hr.manager@example.com",
                "اجتماع الفريق",
                "هل يناسبك صباح الخميس لمراجعة خطة الأسبوع المقبل؟"
            ),
            (
                new("af9a7717-11ec-4fe4-a584-e9b1b50d2154"),
                "hr.manager@example.com",
                "accountant@example.com",
                "مراجعة تقرير المصروفات",
                "يرجى مراجعة تقرير المصروفات وإبلاغي بأي تعديلات مقترحة."
            ),
        };

        var addresses = samples
            .SelectMany(sample => new[] { sample.From, sample.To })
            .Distinct()
            .ToArray();
        var users = await context
            .Users.Where(user => user.IsActive && addresses.Contains(user.Email))
            .ToDictionaryAsync(user => user.Email, user => user.Id);
        var sampleIds = samples.Select(sample => sample.Id).ToArray();
        var existingIds = await context
            .Mails.Where(mail => sampleIds.Contains(mail.Id))
            .Select(mail => mail.Id)
            .ToListAsync();
        var sentAt = DateTime.UtcNow.AddDays(-1);

        foreach (var sample in samples)
        {
            if (
                existingIds.Contains(sample.Id)
                || !users.TryGetValue(sample.From, out var sender)
                || !users.TryGetValue(sample.To, out var recipient)
            )
                continue;

            context.Mails.Add(
                new Mail
                {
                    Id = sample.Id,
                    SenderId = sender,
                    Subject = sample.Subject,
                    Body = $"<p>{sample.Body}</p>",
                    Status = MailStatus.Sent,
                    CreatedAt = sentAt,
                    SentAt = sentAt,
                    Recipients =
                    {
                        new MailRecipient { UserId = recipient, Type = RecipientType.To },
                    },
                }
            );
            sentAt = sentAt.AddHours(-1);
        }

        await context.SaveChangesAsync();
    }

    private static async Task SeedMockMailboxAsync(AppDbContext context, Guid developmentUserId)
    {
        const string body =
            "<p>Lorem ipsum dolor sit amet consectetur adipisicing elit. Consequatur, deserunt. Quasi veniam porro perspiciatis eum repellendus voluptatibus atque ex numquam inventore molestias maxime cupiditate, doloremque fuga consequuntur officia accusantium odio quidem iste tenetur illum cum commodi ipsa vitae? Magni dolor eos aliquid expedita voluptatibus libero!</p>";
        var folders = new[]
        {
            (Folder: MailFolder.Inbox, Count: 42),
            (Folder: MailFolder.Sent, Count: 10),
            (Folder: MailFolder.Archive, Count: 5),
            (Folder: MailFolder.Drafts, Count: 3),
        };
        var users = await context
            .Users.Where(user => user.IsActive && user.Email.EndsWith("@example.com"))
            .OrderBy(user => user.Email)
            .Select(user => user.Id)
            .ToListAsync();
        if (!users.Remove(developmentUserId) || users.Count == 0)
            return;

        var ids = Enumerable
            .Range(1, folders.Sum(folder => folder.Count))
            .Select(number => Guid.Parse($"53414d50-4c45-4d41-8000-{number:D12}"))
            .ToArray();
        var existingIds = (
            await context
                .Mails.Where(mail => ids.Contains(mail.Id))
                .Select(mail => mail.Id)
                .ToListAsync()
        ).ToHashSet();
        var now = DateTime.UtcNow;
        var index = 0;

        foreach (var (folder, count) in folders)
        {
            for (var row = 0; row < count; row++, index++)
            {
                var id = ids[index];
                if (existingIds.Contains(id))
                    continue;

                var number = index + 1;
                var otherUser = users[index % users.Count];
                var outgoing = folder is MailFolder.Sent or MailFolder.Drafts;
                var draft = folder == MailFolder.Drafts;
                var date = now.AddDays(-(index % 30)).AddMinutes(-number * 17);
                context.Mails.Add(
                    new Mail
                    {
                        Id = id,
                        SenderId = outgoing ? developmentUserId : otherUser,
                        Subject = $"Sample Message {number:00}",
                        Body = body,
                        Status = draft ? MailStatus.Draft : MailStatus.Sent,
                        CreatedAt = date,
                        SentAt = draft ? null : date,
                        Recipients =
                        {
                            new MailRecipient
                            {
                                UserId = outgoing ? otherUser : developmentUserId,
                                Type = RecipientType.To,
                                ReadAt = draft || number % 3 != 0 ? null : date,
                                ArchivedAt = folder == MailFolder.Archive ? date : null,
                            },
                        },
                    }
                );
            }
        }

        await context.SaveChangesAsync();
    }

    private static User CreateUser(string fullName, string email, Guid unitId)
    {
        return new User
        {
            FullName = fullName,
            Email = email,
            OrganizationalUnitId = unitId,
        };
    }
}

using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class MailRecipientConfiguration : IEntityTypeConfiguration<MailRecipient>
{
    public void Configure(EntityTypeBuilder<MailRecipient> builder)
    {
        builder.HasKey(x => x.Id);

        builder
            .HasOne(x => x.Mail)
            .WithMany(x => x.Recipients)
            .HasForeignKey(x => x.MailId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.User)
            .WithMany(x => x.ReceivedMails)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Mail can't have same User in To and CC fields;
        builder.HasIndex(x => new { x.MailId, x.UserId }).IsUnique();

        builder.HasIndex(x => new { x.UserId, x.ArchivedAt });
    }
}

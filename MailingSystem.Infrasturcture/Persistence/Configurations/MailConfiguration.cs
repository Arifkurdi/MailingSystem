using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class MailConfiguration : IEntityTypeConfiguration<Mail>
{
    public void Configure(EntityTypeBuilder<Mail> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Subject).IsRequired().HasMaxLength(500);

        builder.Property(x => x.Body).IsRequired();

        builder
            .HasOne(x => x.Sender)
            .WithMany(x => x.SentMails)
            .HasForeignKey(x => x.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.SelectedWorkflowVersion)
            .WithMany()
            .HasForeignKey(x => x.SelectedWorkflowVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.SenderId,
            x.Status,
            x.SentAt,
        });
        builder.Property(x => x.Version).IsConcurrencyToken();
    }
}

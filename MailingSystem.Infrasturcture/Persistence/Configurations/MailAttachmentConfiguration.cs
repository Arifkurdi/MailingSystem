using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class MailAttachmentConfiguration : IEntityTypeConfiguration<MailAttachment>
{
    public void Configure(EntityTypeBuilder<MailAttachment> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.OriginalFileName).IsRequired().HasMaxLength(255);
        builder.Property(a => a.StorageKey).IsRequired().HasMaxLength(100);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(150);
        builder.HasOne(a => a.Mail).WithMany(m => m.Attachments).HasForeignKey(a => a.MailId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.UploadedBy).WithMany().HasForeignKey(a => a.UploadedById)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.MailId);
        builder.HasIndex(a => a.StorageKey).IsUnique();
    }
}

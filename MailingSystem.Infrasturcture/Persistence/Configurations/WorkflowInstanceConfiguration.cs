using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CurrentNodeId).HasMaxLength(256);
        builder.Property(x => x.Version).IsConcurrencyToken();

        builder
            .HasOne(x => x.WorkflowVersion)
            .WithMany()
            .HasForeignKey(x => x.WorkflowVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.Mail)
            .WithOne()
            .HasForeignKey<WorkflowInstance>(x => x.MailId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.StartedBy)
            .WithMany()
            .HasForeignKey(x => x.StartedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.MailId).IsUnique();
        builder.HasIndex(x => new { x.StartedById, x.Status });
        builder.HasIndex(x => new { x.WorkflowVersionId, x.Status });
    }
}

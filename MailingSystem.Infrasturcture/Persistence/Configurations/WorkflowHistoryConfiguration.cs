using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class WorkflowHistoryConfiguration : IEntityTypeConfiguration<WorkflowHistory>
{
    public void Configure(EntityTypeBuilder<WorkflowHistory> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BpmnElementId).HasMaxLength(256);
        builder.Property(x => x.Description).HasMaxLength(2000);

        builder
            .HasOne(x => x.WorkflowInstance)
            .WithMany(x => x.History)
            .HasForeignKey(x => x.WorkflowInstanceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.WorkflowTask)
            .WithMany()
            .HasForeignKey(x => x.WorkflowTaskId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.PerformedBy)
            .WithMany()
            .HasForeignKey(x => x.PerformedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.WorkflowInstanceId, x.CreatedAt });
    }
}

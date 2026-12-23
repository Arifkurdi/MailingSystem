using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class WorkflowVersionConfiguration : IEntityTypeConfiguration<WorkflowVersion>
{
    public void Configure(EntityTypeBuilder<WorkflowVersion> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.BpmnXml).IsRequired();

        builder.Property(x => x.VersionNumber).IsRequired();

        builder.Property(x => x.Status).IsRequired();

        builder.Property(x => x.Version).IsConcurrencyToken();

        builder
            .HasOne(x => x.WorkflowDefinition)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.WorkflowDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CreatedBy)
            .WithMany()
            .HasForeignKey(x => x.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.VersionNumber }).IsUnique();

        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.Status });
        builder
            .HasIndex(x => x.WorkflowDefinitionId, "IX_WorkflowVersions_SingleDraft")
            .IsUnique()
            .HasFilter("\"Status\" = 0");

        builder
            .HasIndex(x => x.WorkflowDefinitionId, "IX_WorkflowVersions_SinglePublished")
            .IsUnique()
            .HasFilter("\"Status\" = 1");
    }
}

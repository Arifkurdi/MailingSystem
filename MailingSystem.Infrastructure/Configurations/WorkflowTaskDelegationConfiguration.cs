using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class WorkflowTaskDelegationConfiguration : IEntityTypeConfiguration<WorkflowTaskDelegation>
{
    public void Configure(EntityTypeBuilder<WorkflowTaskDelegation> builder)
    {
        builder.HasKey(delegation => delegation.Id);
        builder.Property(delegation => delegation.Reason).HasMaxLength(2000);

        builder.HasOne(delegation => delegation.WorkflowTask)
            .WithMany(task => task.Delegations)
            .HasForeignKey(delegation => delegation.WorkflowTaskId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(delegation => delegation.DelegatedBy)
            .WithMany()
            .HasForeignKey(delegation => delegation.DelegatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(delegation => delegation.DelegatedTo)
            .WithMany()
            .HasForeignKey(delegation => delegation.DelegatedToId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(delegation => new { delegation.WorkflowTaskId, delegation.CreatedAt });
        builder.HasIndex(delegation => delegation.WorkflowTaskId, "IX_WorkflowTaskDelegations_SingleActive")
            .IsUnique()
            .HasFilter("\"EndedAt\" IS NULL");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_WorkflowTaskDelegations_DifferentUsers", "\"DelegatedById\" <> \"DelegatedToId\"");
            table.HasCheckConstraint("CK_WorkflowTaskDelegations_Revocation", "\"RevokedAt\" IS NULL OR \"EndedAt\" IS NOT NULL");
        });
    }
}

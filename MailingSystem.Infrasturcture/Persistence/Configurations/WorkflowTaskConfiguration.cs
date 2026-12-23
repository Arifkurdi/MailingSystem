using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class WorkflowTaskConfiguration : IEntityTypeConfiguration<WorkflowTask>
{
    public void Configure(EntityTypeBuilder<WorkflowTask> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BpmnElementId).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.Property(x => x.Version).IsConcurrencyToken();

        builder
            .HasOne(x => x.WorkflowInstance)
            .WithMany(x => x.Tasks)
            .HasForeignKey(x => x.WorkflowInstanceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.AssignedUser)
            .WithMany()
            .HasForeignKey(x => x.AssignedUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.AssignedUnit)
            .WithMany()
            .HasForeignKey(x => x.AssignedUnitId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.AssignedRole)
            .WithMany()
            .HasForeignKey(x => x.AssignedRoleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.DelegatedToUser)
            .WithMany()
            .HasForeignKey(x => x.DelegatedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CompletedBy)
            .WithMany()
            .HasForeignKey(x => x.CompletedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AssignedUserId, x.Status });
        builder.HasIndex(x => new { x.AssignedUnitId, x.Status });
        builder.HasIndex(x => new { x.AssignedUnitId, x.AssignedRoleId, x.Status });
        builder.HasIndex(x => new { x.DelegatedToUserId, x.Status });
        builder.HasIndex(x => new { x.WorkflowInstanceId, x.BpmnElementId }).IsUnique();

        builder
            .HasIndex(x => x.WorkflowInstanceId, "IX_WorkflowTasks_SinglePendingTask")
            .IsUnique()
            .HasFilter($"\"{nameof(WorkflowTask.Status)}\" = {(int)WorkflowTaskStatus.Pending}");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "CK_WorkflowTask_Assignment",
                """
                ("AssignedUserId" IS NOT NULL AND "AssignedUnitId" IS NULL AND "AssignedRoleId" IS NULL)
                OR
                ("AssignedUserId" IS NULL AND "AssignedUnitId" IS NOT NULL AND "AssignedRoleId" IS NULL)
                OR
                ("AssignedUnitId" IS NOT NULL AND "AssignedRoleId" IS NOT NULL)
                """
            )
        );
    }
}

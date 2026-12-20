using MailingSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MailingSystem.Infrastructure.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasKey(role => role.Id);

        builder.Property(role => role.Name).IsRequired().HasMaxLength(150);
        builder.Property(role => role.Code).IsRequired().HasMaxLength(100);

        builder.HasIndex(role => role.Code).IsUnique();
    }
}

using DiplomaGit.Domain.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable("groups");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(g => g.Name)
            .HasColumnName("name")
            .HasMaxLength(Constraints.NameMaxLength);

        builder.Property(g => g.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp");

        builder.Property(g => g.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp");
        
        builder.HasIndex(g => g.Name)
            .HasDatabaseName("ix_groups_name");
        
        builder.Navigation(g => g.Members)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(g => g.Members)
            .WithOne()
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
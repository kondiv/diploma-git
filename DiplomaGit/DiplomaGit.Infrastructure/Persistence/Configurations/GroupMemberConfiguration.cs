using DiplomaGit.Domain.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
    private const int RoleMaxLength = 20;

    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        builder.ToTable("group_members", t => t.HasCheckConstraint(
            "ck_group_members_role",
            "role IN ('Member', 'Manager', 'Reviewer')"));

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(m => m.GroupId)
            .HasColumnName("group_id");

        builder.Property(m => m.UserId)
            .HasColumnName("user_id");

        builder.Property(m => m.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(RoleMaxLength);
        
        builder.HasIndex(m => new { m.GroupId, m.UserId })
            .IsUnique()
            .HasDatabaseName("ux_group_members_group_id_user_id");

        builder.HasIndex(m => m.UserId)
            .HasDatabaseName("ix_group_members_user_id");
    }
}
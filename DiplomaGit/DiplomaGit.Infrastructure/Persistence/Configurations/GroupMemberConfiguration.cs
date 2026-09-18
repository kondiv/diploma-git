using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
    private const int RoleMaxLength = 20;

    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        builder.ToTable("group_members", tableBuilder => tableBuilder.HasCheckConstraint(
            "ck_group_members_role",
            "role IN ('Member', 'Manager', 'Reviewer')"));

        builder.HasKey(m => m.Id)
            .HasName("pk_group_members");

        builder.Property(m => m.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(m => m.GroupId)
            .HasColumnName("group_id")
            .IsRequired();

        builder.Property(m => m.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(m => m.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(RoleMaxLength)
            .IsRequired();

        builder.HasIndex(m => new { m.GroupId, m.UserId })
            .IsUnique()
            .HasDatabaseName("ux_group_members_group_id_user_id");

        builder.HasIndex(m => m.GroupId)
            .IsUnique()
            .HasFilter("role = 'Manager'")
            .HasDatabaseName("ux_group_members_group_id_manager");

        builder.HasIndex(m => m.UserId)
            .HasDatabaseName("ix_group_members_user_id");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .HasConstraintName("fk_group_members_users_user_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

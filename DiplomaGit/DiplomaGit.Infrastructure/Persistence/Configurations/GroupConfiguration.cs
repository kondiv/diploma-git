using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    private const int StatusMaxLength = 20;

    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable("groups", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_groups_status",
                "status IN ('Active', 'Deleting', 'DeletionFailed')");
            tableBuilder.HasCheckConstraint(
                "ck_groups_pending_admin_differs",
                "pending_admin_user_id IS NULL OR pending_admin_user_id <> admin_user_id");
        });

        builder.HasKey(g => g.Id)
            .HasName("pk_groups");

        builder.Property(g => g.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(g => g.Name)
            .HasColumnName("name")
            .HasMaxLength(GroupConstraints.NameMaxLength)
            .IsRequired();

        builder.Property(g => g.CreatedByUserId)
            .HasColumnName("created_by_user_id")
            .IsRequired();

        builder.Property(g => g.AdminUserId)
            .HasColumnName("admin_user_id")
            .IsRequired();

        builder.Property(g => g.PendingAdminUserId)
            .HasColumnName("pending_admin_user_id");

        builder.Property(g => g.MembersCanViewDocuments)
            .HasColumnName("members_can_view_documents")
            .IsRequired();

        builder.Property(g => g.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(StatusMaxLength)
            .IsRequired();

        builder.Property(g => g.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(g => g.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .IsRowVersion();

        builder.HasIndex(g => g.Name)
            .HasDatabaseName("ix_groups_name");

        builder.HasIndex(g => g.AdminUserId)
            .HasDatabaseName("ix_groups_admin_user_id");

        builder.HasIndex(g => g.PendingAdminUserId)
            .HasDatabaseName("ix_groups_pending_admin_user_id");

        builder.Navigation(g => g.Members)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(g => g.Members)
            .WithOne()
            .HasForeignKey(m => m.GroupId)
            .HasConstraintName("fk_group_members_groups_group_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(g => g.CreatedByUserId)
            .HasConstraintName("fk_groups_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

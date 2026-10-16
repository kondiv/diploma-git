using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentUserAccessConfiguration
    : IEntityTypeConfiguration<DocumentUserAccess>
{
    public void Configure(EntityTypeBuilder<DocumentUserAccess> builder)
    {
        builder.ToTable("user_access", table =>
        {
            table.HasCheckConstraint(
                "ck_user_access_at_least_one_permission",
                "can_view OR can_comment OR can_edit OR can_manage_git");
            table.HasCheckConstraint(
                "ck_user_access_comment_requires_view",
                "NOT can_comment OR can_view");
            table.HasCheckConstraint(
                "ck_user_access_edit_requires_comment",
                "NOT can_edit OR can_comment");
            table.HasCheckConstraint(
                "ck_user_access_git_requires_edit",
                "NOT can_manage_git OR can_edit");
        });

        builder.HasKey(access => new { access.UserId, access.DocumentId })
            .HasName("pk_user_access");
        builder.Property(access => access.UserId)
            .HasColumnName("user_id");
        builder.Property(access => access.DocumentId)
            .HasColumnName("document_id");
        builder.Property(access => access.CanView)
            .HasColumnName("can_view")
            .IsRequired();
        builder.Property(access => access.CanComment)
            .HasColumnName("can_comment")
            .IsRequired();
        builder.Property(access => access.CanEdit)
            .HasColumnName("can_edit")
            .IsRequired();
        builder.Property(access => access.CanManageGit)
            .HasColumnName("can_manage_git")
            .IsRequired();
        builder.Property(access => access.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(access => access.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property<uint>("Version")
            .HasColumnName("xmin")
            .IsRowVersion();

        builder.HasIndex(access => access.DocumentId)
            .HasDatabaseName("ix_user_access_document_id");

        builder.HasOne<User>().WithMany()
            .HasForeignKey(access => access.UserId)
            .HasConstraintName("fk_user_access_users_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany()
            .HasForeignKey(access => access.DocumentId)
            .HasConstraintName("fk_user_access_documents_document_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents", table =>
        {
            table.HasCheckConstraint("ck_documents_title_not_blank", "btrim(title) <> ''");
            table.HasCheckConstraint(
                "ck_documents_storage_key",
                "storage_key IS NULL OR (octet_length(storage_key) BETWEEN 1 AND 1024 AND btrim(storage_key) <> '')");
            table.HasCheckConstraint(
                "ck_documents_content_object",
                "jsonb_typeof(content) = 'object'");
        });

        builder.HasKey(document => document.Id).HasName("pk_documents");
        builder.Property(document => document.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(document => document.Title).HasColumnName("title")
            .HasMaxLength(DocumentConstraints.TitleMaxLength).IsRequired();
        builder.Property(document => document.CreatedByUserId)
            .HasColumnName("created_by_user_id").IsRequired();
        builder.Property(document => document.GroupId).HasColumnName("group_id");
        builder.Property(document => document.TemplateId).HasColumnName("template_id");
        builder.Property(document => document.StyleId).HasColumnName("style_id");
        builder.Property(document => document.StorageKey)
            .HasColumnName("storage_key").HasColumnType("text");
        builder.Property(document => document.ContentJson)
            .HasColumnName("content").HasColumnType("jsonb").IsRequired();
        builder.Property(document => document.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(document => document.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();

        builder.HasIndex(document => document.CreatedByUserId)
            .HasDatabaseName("ix_documents_created_by_user_id");
        builder.HasIndex(document => document.GroupId)
            .HasDatabaseName("ix_documents_group_id");
        builder.HasIndex(document => document.TemplateId)
            .HasDatabaseName("ix_documents_template_id");
        builder.HasIndex(document => document.StyleId)
            .HasDatabaseName("ix_documents_style_id");
        builder.HasIndex(document => document.StorageKey)
            .IsUnique()
            .HasFilter("storage_key IS NOT NULL")
            .HasDatabaseName("ux_documents_storage_key");

        builder.HasOne<User>().WithMany().HasForeignKey(document => document.CreatedByUserId)
            .HasConstraintName("fk_documents_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Group>().WithMany().HasForeignKey(document => document.GroupId)
            .HasConstraintName("fk_documents_groups_group_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentTemplate>().WithMany().HasForeignKey(document => document.TemplateId)
            .HasConstraintName("fk_documents_templates_template_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentStyle>().WithMany().HasForeignKey(document => document.StyleId)
            .HasConstraintName("fk_documents_styles_style_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

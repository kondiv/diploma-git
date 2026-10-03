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
            table.HasCheckConstraint("ck_documents_storage_key",
                "octet_length(storage_key) BETWEEN 1 AND 1024 AND btrim(storage_key) <> ''");
        });
        builder.HasKey(d => d.Id).HasName("pk_documents");
        builder.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(d => d.Title).HasColumnName("title")
            .HasMaxLength(DocumentConstraints.TitleMaxLength).IsRequired();
        builder.Property(d => d.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(d => d.GroupId).HasColumnName("group_id");
        builder.Property(d => d.TemplateId).HasColumnName("template_id").IsRequired();
        builder.Property(d => d.StorageKey).HasColumnName("storage_key").HasColumnType("text").IsRequired();
        builder.Property(d => d.CreatedAtUtc).HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(d => d.UpdatedAtUtc).HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        builder.HasIndex(d => d.CreatedByUserId).HasDatabaseName("ix_documents_created_by_user_id");
        builder.HasIndex(d => d.GroupId).HasDatabaseName("ix_documents_group_id");
        builder.HasIndex(d => d.TemplateId).HasDatabaseName("ix_documents_template_id");
        builder.HasIndex(d => d.StorageKey).IsUnique().HasDatabaseName("ux_documents_storage_key");
        builder.HasOne<User>().WithMany().HasForeignKey(d => d.CreatedByUserId)
            .HasConstraintName("fk_documents_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Group>().WithMany().HasForeignKey(d => d.GroupId)
            .HasConstraintName("fk_documents_groups_group_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentTemplate>().WithMany().HasForeignKey(d => d.TemplateId)
            .HasConstraintName("fk_documents_templates_template_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

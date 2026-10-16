using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentTemplateConfiguration : IEntityTypeConfiguration<DocumentTemplate>
{
    public void Configure(EntityTypeBuilder<DocumentTemplate> builder)
    {
        builder.ToTable("document_templates", table =>
        {
            table.HasCheckConstraint("ck_document_templates_scope",
                "group_id IS NULL OR created_by_user_id IS NOT NULL");
            table.HasCheckConstraint("ck_document_templates_name_not_blank", "btrim(name) <> ''");
            table.HasCheckConstraint("ck_document_templates_structure_object",
                "jsonb_typeof(structure) = 'object'");
        });
        builder.HasKey(t => t.Id).HasName("pk_document_templates");
        builder.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(t => t.Name).HasColumnName("name")
            .HasMaxLength(DocumentConstraints.DefinitionNameMaxLength).IsRequired();
        builder.Property(t => t.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(t => t.GroupId).HasColumnName("group_id");
        builder.Ignore(t => t.IsSystem);
        builder.Ignore(t => t.Structure);
        builder.Property(t => t.StyleId).HasColumnName("style_id").IsRequired();
        builder.Property(t => t.StructureJson).HasColumnName("structure")
            .HasColumnType("jsonb").IsRequired();
        builder.Property(t => t.CreatedAtUtc).HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(t => t.UpdatedAtUtc).HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        builder.HasIndex(t => t.CreatedByUserId).HasDatabaseName("ix_document_templates_created_by_user_id");
        builder.HasIndex(t => t.GroupId).HasDatabaseName("ix_document_templates_group_id");
        builder.HasIndex(t => t.StyleId).HasDatabaseName("ix_document_templates_style_id");
        builder.HasOne<User>().WithMany().HasForeignKey(t => t.CreatedByUserId)
            .HasConstraintName("fk_document_templates_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Group>().WithMany().HasForeignKey(t => t.GroupId)
            .HasConstraintName("fk_document_templates_groups_group_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentStyle>().WithMany().HasForeignKey(t => t.StyleId)
            .HasConstraintName("fk_document_templates_styles_style_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

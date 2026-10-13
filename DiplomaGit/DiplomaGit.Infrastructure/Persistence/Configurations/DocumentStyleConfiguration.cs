using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentStyleConfiguration : IEntityTypeConfiguration<DocumentStyle>
{
    public void Configure(EntityTypeBuilder<DocumentStyle> builder)
    {
        builder.ToTable("document_styles", table =>
        {
            table.HasCheckConstraint("ck_document_styles_scope",
                "group_id IS NULL OR created_by_user_id IS NOT NULL");
            table.HasCheckConstraint("ck_document_styles_name_not_blank", "btrim(name) <> ''");
            table.HasCheckConstraint("ck_document_styles_formatting_object",
                "jsonb_typeof(formatting) = 'object'");
        });
        builder.HasKey(s => s.Id).HasName("pk_document_styles");
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.Name).HasColumnName("name")
            .HasMaxLength(DocumentConstraints.DefinitionNameMaxLength).IsRequired();
        builder.Property(s => s.CreatedByUserId).HasColumnName("created_by_user_id");
        builder.Property(s => s.GroupId).HasColumnName("group_id");
        builder.Ignore(s => s.IsSystem);
        builder.Ignore(s => s.Definition);
        builder.Property(s => s.FormattingJson).HasColumnName("formatting")
            .HasColumnType("jsonb").IsRequired();
        builder.Property(s => s.CreatedAtUtc).HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(s => s.UpdatedAtUtc).HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        builder.HasIndex(s => s.CreatedByUserId).HasDatabaseName("ix_document_styles_created_by_user_id");
        builder.HasIndex(s => s.GroupId).HasDatabaseName("ix_document_styles_group_id");
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.CreatedByUserId)
            .HasConstraintName("fk_document_styles_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Group>().WithMany().HasForeignKey(s => s.GroupId)
            .HasConstraintName("fk_document_styles_groups_group_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

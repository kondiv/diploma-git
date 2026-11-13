using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentCommentConfiguration : IEntityTypeConfiguration<DocumentComment>
{
    public void Configure(EntityTypeBuilder<DocumentComment> builder)
    {
        builder.ToTable("document_comments", table =>
        {
            table.HasCheckConstraint(
                "ck_document_comments_range",
                "range_start >= 0 AND range_end > range_start");
            table.HasCheckConstraint("ck_document_comments_text", "btrim(text) <> ''");
        });

        builder.HasKey(comment => comment.Id)
            .HasName("pk_document_comments");
        builder.HasAlternateKey(comment => new { comment.DocumentId, comment.Id })
            .HasName("uq_document_comments_scope");

        builder.Property(comment => comment.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(comment => comment.DocumentId)
            .HasColumnName("document_id");
        builder.Property(comment => comment.AuthorUserId)
            .HasColumnName("author_user_id");
        builder.Property(comment => comment.CommitSha)
            .HasColumnName("commit_sha")
            .HasMaxLength(64);
        builder.Property(comment => comment.BlockId)
            .HasColumnName("block_id");
        builder.Property(comment => comment.RangeStart)
            .HasColumnName("range_start");
        builder.Property(comment => comment.RangeEnd)
            .HasColumnName("range_end");
        builder.Property(comment => comment.SelectedTextHash)
            .HasColumnName("selected_text_hash")
            .HasMaxLength(64);
        builder.Property(comment => comment.SelectedTextSnapshot)
            .HasColumnName("selected_text_snapshot")
            .HasMaxLength(DocumentComment.MaximumSelectionLength);
        builder.Property(comment => comment.Text)
            .HasColumnName("text")
            .HasMaxLength(4000);
        builder.Property(comment => comment.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20);
        builder.Property(comment => comment.IsAnchorStale)
            .HasColumnName("is_anchor_stale");
        builder.Property(comment => comment.ResolvedByUserId)
            .HasColumnName("resolved_by_user_id");
        builder.Property(comment => comment.ResolvedAtUtc)
            .HasColumnName("resolved_at_utc");
        builder.Property(comment => comment.DeletedAtUtc)
            .HasColumnName("deleted_at_utc");
        builder.Property(comment => comment.CreatedAtUtc)
            .HasColumnName("created_at_utc");
        builder.Property(comment => comment.UpdatedAtUtc)
            .HasColumnName("updated_at_utc");
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(comment => new { comment.DocumentId, comment.CreatedAtUtc })
            .HasDatabaseName("ix_document_comments_document_created");
        builder.HasIndex(comment => new { comment.DocumentId, comment.Status })
            .HasDatabaseName("ix_document_comments_document_status");
        builder.HasIndex(comment => comment.AuthorUserId)
            .HasDatabaseName("ix_document_comments_author");
        builder.HasIndex(comment => comment.ResolvedByUserId)
            .HasDatabaseName("ix_document_comments_resolver");

        builder.HasOne<Document>()
            .WithMany()
            .HasForeignKey(comment => comment.DocumentId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_document_comments_document");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(comment => comment.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_document_comments_author");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(comment => comment.ResolvedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_document_comments_resolver");
    }
}

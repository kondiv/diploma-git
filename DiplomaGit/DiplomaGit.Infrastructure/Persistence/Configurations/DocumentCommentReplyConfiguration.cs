using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentCommentReplyConfiguration : IEntityTypeConfiguration<DocumentCommentReply>
{
    public void Configure(EntityTypeBuilder<DocumentCommentReply> builder)
    {
        builder.ToTable("document_comment_replies", table => table.HasCheckConstraint("ck_document_comment_replies_text", "btrim(text) <> ''"));
        builder.HasKey(x => x.Id).HasName("pk_document_comment_replies");
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.DocumentId).HasColumnName("document_id");
        builder.Property(x => x.CommentId).HasColumnName("comment_id");
        builder.Property(x => x.AuthorUserId).HasColumnName("author_user_id");
        builder.Property(x => x.RequestId).HasColumnName("request_id");
        builder.Property(x => x.Text).HasColumnName("text").HasMaxLength(4000);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.DeletedAtUtc).HasColumnName("deleted_at_utc");
        builder.HasIndex(x => new { x.DocumentId, x.CommentId, x.CreatedAtUtc, x.Id }).HasDatabaseName("ix_document_comment_replies_page");
        builder.HasIndex(x => new { x.CommentId, x.AuthorUserId, x.RequestId }).IsUnique().HasDatabaseName("uq_document_comment_replies_request");
        builder.HasIndex(x => x.AuthorUserId).HasDatabaseName("ix_document_comment_replies_author");
        builder.HasOne<DocumentComment>().WithMany().HasForeignKey(x => new { x.DocumentId, x.CommentId })
            .HasPrincipalKey(x => new { x.DocumentId, x.Id }).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_document_comment_replies_comment");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_document_comment_replies_author");
    }
}

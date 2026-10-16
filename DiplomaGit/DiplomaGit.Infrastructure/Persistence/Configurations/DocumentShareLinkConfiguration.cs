using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class DocumentShareLinkConfiguration : IEntityTypeConfiguration<DocumentShareLink>
{
    public void Configure(EntityTypeBuilder<DocumentShareLink> builder)
    {
        builder.ToTable("document_share_links", table =>
        {
            table.HasCheckConstraint(
                "ck_document_share_links_token_hash_not_blank",
                "length(btrim(token_hash)) > 0");
            table.HasCheckConstraint(
                "ck_document_share_links_claim_state",
                "(claimed_by_user_id IS NULL) = (claimed_at_utc IS NULL)");
        });

        builder.HasKey(link => link.Id).HasName("pk_document_share_links");
        builder.Property(link => link.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(link => link.DocumentId).HasColumnName("document_id").IsRequired();
        builder.Property(link => link.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(link => link.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
        builder.Property(link => link.Permission).HasColumnName("permission").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(link => link.ExpiresAtUtc).HasColumnName("expires_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(link => link.ClaimedByUserId).HasColumnName("claimed_by_user_id");
        builder.Property(link => link.ClaimedAtUtc).HasColumnName("claimed_at_utc").HasColumnType("timestamp with time zone");
        builder.Property(link => link.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();

        builder.HasIndex(link => link.TokenHash)
            .IsUnique()
            .HasDatabaseName("ux_document_share_links_token_hash");
        builder.HasIndex(link => link.DocumentId)
            .HasDatabaseName("ix_document_share_links_document_id");
        builder.HasIndex(link => link.CreatedByUserId)
            .HasDatabaseName("ix_document_share_links_created_by_user_id");
        builder.HasIndex(link => link.ClaimedByUserId)
            .HasDatabaseName("ix_document_share_links_claimed_by_user_id");

        builder.HasOne<Document>().WithMany()
            .HasForeignKey(link => link.DocumentId)
            .HasConstraintName("fk_document_share_links_documents_document_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany()
            .HasForeignKey(link => link.CreatedByUserId)
            .HasConstraintName("fk_document_share_links_users_created_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany()
            .HasForeignKey(link => link.ClaimedByUserId)
            .HasConstraintName("fk_document_share_links_users_claimed_by_user_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

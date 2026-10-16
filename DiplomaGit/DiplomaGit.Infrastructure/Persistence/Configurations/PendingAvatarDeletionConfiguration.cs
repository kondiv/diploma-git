using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class PendingAvatarDeletionConfiguration : IEntityTypeConfiguration<PendingAvatarDeletion>
{
    public void Configure(EntityTypeBuilder<PendingAvatarDeletion> builder)
    {
        builder.ToTable("pending_avatar_deletions");
        builder.HasKey(value => value.Id).HasName("pk_pending_avatar_deletions");
        builder.Property(value => value.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(value => value.AvatarKey).HasColumnName("avatar_key")
            .HasMaxLength(UserConstraints.AvatarKeyMaxLength).IsRequired();
        builder.Property(value => value.CreatedAtUtc).HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(value => new { value.CreatedAtUtc, value.Id })
            .HasDatabaseName("ix_pending_avatar_deletions_created_at_utc_id");
    }
}

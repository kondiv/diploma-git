using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", tableBuilder => tableBuilder.HasCheckConstraint(
            "ck_users_email_consistency",
            "(email IS NULL AND normalized_email IS NULL AND email_verified = FALSE) " +
            "OR (email IS NOT NULL AND normalized_email IS NOT NULL)"));

        builder.HasKey(u => u.Id)
            .HasName("pk_users");

        builder.Property(u => u.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(u => u.IdentityIssuer)
            .HasColumnName("identity_issuer")
            .HasMaxLength(UserConstraints.IdentityIssuerMaxLength)
            .IsRequired();

        builder.Property(u => u.IdentitySubject)
            .HasColumnName("identity_subject")
            .HasMaxLength(UserConstraints.IdentitySubjectMaxLength)
            .IsRequired();

        builder.Property(u => u.Username)
            .HasColumnName("username")
            .HasMaxLength(UserConstraints.UsernameMaxLength)
            .IsRequired();

        builder.Property(u => u.DisplayName)
            .HasColumnName("display_name")
            .HasMaxLength(UserConstraints.DisplayNameMaxLength)
            .IsRequired();

        builder.Property(u => u.Email)
            .HasColumnName("email")
            .HasMaxLength(UserConstraints.EmailMaxLength);

        builder.Property(u => u.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(UserConstraints.EmailMaxLength);

        builder.Property(u => u.EmailVerified)
            .HasColumnName("email_verified")
            .IsRequired();

        builder.Property(u => u.AvatarKey)
            .HasColumnName("avatar_key")
            .HasMaxLength(UserConstraints.AvatarKeyMaxLength);

        builder.Property(u => u.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(u => u.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property<uint>("Version")
            .HasColumnName("xmin")
            .IsRowVersion();

        builder.HasIndex(u => new { u.IdentityIssuer, u.IdentitySubject })
            .IsUnique()
            .HasDatabaseName("ux_users_identity_issuer_identity_subject");

        builder.HasIndex(u => u.Username)
            .HasDatabaseName("ix_users_username");

        builder.HasIndex(u => u.NormalizedEmail)
            .HasFilter("normalized_email IS NOT NULL")
            .HasDatabaseName("ix_users_normalized_email");
    }
}

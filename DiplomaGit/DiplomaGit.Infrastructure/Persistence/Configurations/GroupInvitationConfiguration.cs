using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class GroupInvitationConfiguration : IEntityTypeConfiguration<GroupInvitation>
{
    public void Configure(EntityTypeBuilder<GroupInvitation> builder)
    {
        builder.ToTable("group_invitations", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint(
                "ck_group_invitations_lifetime",
                "lifetime IS NULL OR lifetime BETWEEN 1 AND 30");
            tableBuilder.HasCheckConstraint(
                "ck_group_invitations_expiry",
                "(lifetime IS NULL AND expires_at_utc IS NULL) OR " +
                "(lifetime IS NOT NULL AND expires_at_utc IS NOT NULL AND expires_at_utc > created_at_utc)");
            tableBuilder.HasCheckConstraint(
                "ck_group_invitations_response_recipient",
                "status NOT IN ('Accepted','Rejected') OR recipient_user_id IS NOT NULL");
        });

        builder.HasKey(invitation => invitation.Id)
            .HasName("pk_group_invitations");

        builder.Property(invitation => invitation.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(invitation => invitation.GroupId)
            .HasColumnName("group_id");
        builder.Property(invitation => invitation.CreatedByUserId)
            .HasColumnName("created_by_user_id");
        builder.Property(invitation => invitation.RecipientUserId)
            .HasColumnName("recipient_user_id");

        builder.Property(invitation => invitation.Email)
            .HasColumnName("email")
            .HasMaxLength(UserConstraints.EmailMaxLength);
        builder.Property(invitation => invitation.NormalizedEmail)
            .HasColumnName("normalized_email")
            .HasMaxLength(UserConstraints.EmailMaxLength);

        builder.Property(invitation => invitation.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20);
        builder.Property(invitation => invitation.Lifetime)
            .HasColumnName("lifetime");
        builder.Property(invitation => invitation.CreatedAtUtc)
            .HasColumnName("created_at_utc");
        builder.Property(invitation => invitation.UpdatedAtUtc)
            .HasColumnName("updated_at_utc");
        builder.Property(invitation => invitation.ExpiresAtUtc)
            .HasColumnName("expires_at_utc");
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(invitation => new { invitation.GroupId, invitation.NormalizedEmail })
            .IsUnique()
            .HasFilter("status = 'Pending'")
            .HasDatabaseName("ux_group_invitations_pending_email");
        builder.HasIndex(invitation => invitation.NormalizedEmail)
            .HasDatabaseName("ix_group_invitations_email");
        builder.HasIndex(invitation => invitation.CreatedByUserId)
            .HasDatabaseName("ix_group_invitations_sender");
        builder.HasIndex(invitation => invitation.RecipientUserId)
            .HasDatabaseName("ix_group_invitations_recipient");
        builder.HasIndex(invitation => invitation.ExpiresAtUtc)
            .HasFilter("status = 'Pending' AND expires_at_utc IS NOT NULL")
            .HasDatabaseName("ix_group_invitations_expiry");

        builder.HasOne<Group>()
            .WithMany()
            .HasForeignKey(invitation => invitation.GroupId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_group_invitations_group");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_group_invitations_sender");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_group_invitations_recipient");
    }
}

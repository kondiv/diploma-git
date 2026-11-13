using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class StateChangeConfiguration : IEntityTypeConfiguration<StateChange>
{
    public void Configure(EntityTypeBuilder<StateChange> builder)
    {
        builder.ToTable("state_changes");
        builder.HasKey(x => x.Id).HasName("pk_state_changes");
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.GroupId).HasColumnName("group_id");
        builder.Property(x => x.DocumentId).HasColumnName("document_id");
        builder.Property(x => x.InvitationId).HasColumnName("invitation_id");
        builder.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(32);
        builder.Property(x => x.Recipients).HasColumnName("recipients");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.DueAtUtc).HasColumnName("due_at_utc");
        builder.HasIndex(x => new { x.DueAtUtc, x.Id }).HasDatabaseName("ix_state_changes_due");
        builder.Property<uint>("xmin").IsRowVersion();
        // No resource FK: group/invitation deletion must not erase its invalidation.
    }
}

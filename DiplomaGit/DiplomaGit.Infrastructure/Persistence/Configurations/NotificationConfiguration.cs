using DiplomaGit.Domain.Notifications;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(x => x.Id).HasName("pk_notifications");
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(80);
        builder.Property(x => x.ReferenceId).HasColumnName("reference_id");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(300);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(x => x.ReadAtUtc).HasColumnName("read_at_utc");
        builder.Property(x => x.PendingDelivery).HasColumnName("pending_delivery");
        builder.Property<uint>("xmin").IsRowVersion();
        builder.HasIndex(x => new { x.UserId, x.Type, x.ReferenceId }).IsUnique().HasDatabaseName("ux_notifications_reference");
        builder.HasIndex(x => new { x.UserId, x.CreatedAtUtc }).HasDatabaseName("ix_notifications_user_created");
        builder.HasIndex(x => x.PendingDelivery).HasFilter("pending_delivery = TRUE").HasDatabaseName("ix_notifications_pending_delivery");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_notifications_user");
    }
}

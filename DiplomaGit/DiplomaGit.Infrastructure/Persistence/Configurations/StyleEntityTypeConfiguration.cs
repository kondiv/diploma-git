using DiplomaGit.Domain.Styles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DiplomaGit.Infrastructure.Persistence.Configurations;

public sealed class StyleEntityTypeConfiguration : IEntityTypeConfiguration<Style>
{
    public void Configure(EntityTypeBuilder<Style> builder)
    {
        builder.ToTable("styles");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(s => s.Name)
            .HasColumnName("name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(s => s.GroupId)
            .HasColumnName("group_id");

        builder.Property(s => s.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.Property(s => s.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .IsRequired();

        // Сейчас — отдельная колонка под текущую схему.
        // При росте конфига стоит перейти на builder.Property(s => s.Config)
        // с value converter в jsonb/nvarchar(max), чтобы не мигрировать
        // схему под каждое новое свойство.
        builder.OwnsOne(s => s.Config, cfg =>
        {
            cfg.Property(c => c.Padding)
                .HasColumnName("padding")
                .HasMaxLength(255);
        });
    }
}
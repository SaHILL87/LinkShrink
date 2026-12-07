using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Persistence.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkShrink.Infrastructure.Persistence.Configurations;

public sealed class UrlMappingDtoConfiguration : IEntityTypeConfiguration<UrlMappingDto>
{
    public const string TableName = "url_mappings";
    public const string PrimaryKeyName = "pk_url_mappings";
    public const string UserForeignKeyName = "fk_url_mappings_users_user_id";
    public const string ShortCodeUniqueIndexName = "ux_url_mappings_short_code";
    public const string ActiveUserUrlHashUniqueIndexName = "ux_url_mappings_active_user_hash";
    public const string UserIdDescendingIndexName = "ix_urls_user_id";
    public const string ExpiresAtIndexName = "ix_urls_expires";

    public void Configure(EntityTypeBuilder<UrlMappingDto> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(x => x.Id)
            .HasName(PrimaryKeyName);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.ShortCode)
            .HasColumnName("short_code")
            .HasColumnType($"varchar({ShortCode.MaxLength})")
            .HasMaxLength(ShortCode.MaxLength)
            .UseCollation("C")
            .IsRequired();

        builder.Property(x => x.LongUrl)
            .HasColumnName("long_url")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.LongUrlHash)
            .HasColumnName("long_url_hash")
            .HasColumnType("bytea")
            .IsRequired();

        builder.Property(x => x.UserId)
            .HasColumnName("user_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.HasOne<UserDto>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .HasConstraintName(UserForeignKeyName)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .HasColumnName("expires_at")
            .HasColumnType("timestamptz");

        builder.Property(x => x.ClickCount)
            .HasColumnName("click_count")
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsRequired();

        builder.Property(x => x.IsDisabled)
            .HasColumnName("is_disabled")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasIndex(x => x.ShortCode)
            .IsUnique()
            .HasDatabaseName(ShortCodeUniqueIndexName);

        builder.HasIndex(x => new { x.UserId, x.LongUrlHash })
            .IsUnique()
            .HasFilter("is_disabled = false")
            .HasDatabaseName(ActiveUserUrlHashUniqueIndexName);

        builder.HasIndex(x => new { x.UserId, x.Id })
            .IsDescending(false, true)
            .HasDatabaseName(UserIdDescendingIndexName);

        builder.HasIndex(x => x.ExpiresAt)
            .HasFilter("expires_at IS NOT NULL")
            .HasDatabaseName(ExpiresAtIndexName);
    }
}

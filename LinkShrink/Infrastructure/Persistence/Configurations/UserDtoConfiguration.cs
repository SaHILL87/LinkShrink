using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Persistence.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkShrink.Infrastructure.Persistence.Configurations;

public sealed class UserDtoConfiguration : IEntityTypeConfiguration<UserDto>
{
    public const string TableName = "users";
    public const string PrimaryKeyName = "pk_users";
    public const string EmailUniqueIndexName = "ux_users_email";

    public void Configure(EntityTypeBuilder<UserDto> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(x => x.Id)
            .HasName(PrimaryKeyName);

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(x => x.Email)
            .HasColumnName("email")
            .HasColumnType($"varchar({Email.MaxLength})")
            .HasMaxLength(Email.MaxLength)
            .IsRequired();

        builder.Property(x => x.PasswordHash)
            .HasColumnName("password_hash")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName(EmailUniqueIndexName);
    }
}

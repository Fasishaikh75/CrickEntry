using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> builder)
    {
        builder.ToTable("AdminUsers", table =>
        {
            table.HasCheckConstraint(
                "CK_AdminUsers_Role",
                "[role] IN ('ADMIN', 'STAFF')");
        });

        builder.HasKey(x => x.AdminId);

        builder.Property(x => x.AdminId)
            .HasColumnName("admin_id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Username)
            .HasColumnName("username")
            .HasMaxLength(64)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(512)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.Role)
            .HasColumnName("role")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => UserRoleValues.Parse(v))
            .IsRequired();

        builder.Property(x => x.FailedAttempts)
            .HasColumnName("failed_attempts")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.LockedUntilUtc)
            .HasColumnName("locked_until_utc")
            .HasColumnType("datetime2(0)");

        builder.Property(x => x.MustChangePassword)
            .HasColumnName("must_change_password")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.HasIndex(x => x.Username)
            .IsUnique()
            .HasDatabaseName("UX_AdminUsers_Username");
    }
}

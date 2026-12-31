using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(x => x.AuditId);

        builder.Property(x => x.AuditId)
            .HasColumnName("audit_id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.AtUtc)
            .HasColumnName("at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.Property(x => x.AdminId)
            .HasColumnName("admin_id");

        builder.Property(x => x.Action)
            .HasColumnName("action")
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.EntityType)
            .HasColumnName("entity_type")
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.EntityId)
            .HasColumnName("entity_id")
            .HasMaxLength(64)
            .IsUnicode(false);

        builder.Property(x => x.DetailsJson)
            .HasColumnName("details_json")
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.IpHash)
            .HasColumnName("ip_hash")
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsRequired();

        builder.HasOne(x => x.Admin)
            .WithMany(u => u.AuditLogs)
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.AtUtc)
            .HasDatabaseName("IX_AuditLogs_AtUtc");
    }
}

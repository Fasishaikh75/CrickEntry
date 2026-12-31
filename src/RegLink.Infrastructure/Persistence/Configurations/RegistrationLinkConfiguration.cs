using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class RegistrationLinkConfiguration : IEntityTypeConfiguration<RegistrationLink>
{
    public void Configure(EntityTypeBuilder<RegistrationLink> builder)
    {
        builder.ToTable("RegistrationLinks", table =>
        {
            table.HasCheckConstraint(
                "CK_RegistrationLinks_IdDocMode",
                "[id_doc_mode] IN ('REQUIRED', 'OPTIONAL', 'OFF')");
            table.HasCheckConstraint(
                "CK_RegistrationLinks_MaxRegistrations",
                "[max_registrations] IS NULL OR [max_registrations] > 0");
            table.HasCheckConstraint(
                "CK_RegistrationLinks_NextRegNumber",
                "[next_reg_number] >= 1");
            table.HasCheckConstraint(
                "CK_RegistrationLinks_AgeCategoriesJson",
                "ISJSON([age_categories_json]) = 1");
            table.HasCheckConstraint(
                "CK_RegistrationLinks_TshirtSizesJson",
                "ISJSON([tshirt_sizes_json]) = 1");
            table.HasCheckConstraint(
                "CK_RegistrationLinks_PurgeDays",
                "[purge_docs_after_days] IS NULL OR [purge_docs_after_days] >= 1");
        });

        builder.HasKey(x => x.LinkId);

        builder.Property(x => x.LinkId)
            .HasColumnName("link_id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.TournamentId)
            .HasColumnName("tournament_id")
            .IsRequired();

        builder.Property(x => x.Slug)
            .HasColumnName("slug")
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(150)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.Details)
            .HasColumnName("details")
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.BannerPath)
            .HasColumnName("banner_path")
            .HasMaxLength(260)
            .IsUnicode(true);

        builder.Property(x => x.OpensAtUtc)
            .HasColumnName("opens_at_utc")
            .HasColumnType("datetime2(0)");

        builder.Property(x => x.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.Property(x => x.IsOpen)
            .HasColumnName("is_open")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.MaxRegistrations)
            .HasColumnName("max_registrations");

        builder.Property(x => x.AgeCategoriesJson)
            .HasColumnName("age_categories_json")
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("[]")
            .IsRequired();

        builder.Property(x => x.AgeOnDate)
            .HasColumnName("age_on_date")
            .HasColumnType("date");

        builder.Property(x => x.TshirtSizesJson)
            .HasColumnName("tshirt_sizes_json")
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("[\"XS\",\"S\",\"M\",\"L\",\"XL\",\"XXL\",\"3XL\"]")
            .IsRequired();

        builder.Property(x => x.IdDocMode)
            .HasColumnName("id_doc_mode")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => IdDocModeValues.Parse(v))
            .IsRequired();

        builder.Property(x => x.IdDocLabel)
            .HasColumnName("id_doc_label")
            .HasMaxLength(80)
            .IsUnicode(true)
            .HasDefaultValue("Aadhaar card")
            .IsRequired();

        builder.Property(x => x.NextRegNumber)
            .HasColumnName("next_reg_number")
            .HasDefaultValue(1)
            .IsRequired();

        builder.Property(x => x.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.PurgeDocsAfterDays)
            .HasColumnName("purge_docs_after_days");

        builder.Property(x => x.DocsPurgedAtUtc)
            .HasColumnName("docs_purged_at_utc")
            .HasColumnType("datetime2(0)");

        builder.Property(x => x.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .HasColumnName("updated_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.HasOne(x => x.Tournament)
            .WithMany(t => t.RegistrationLinks)
            .HasForeignKey(x => x.TournamentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Creator)
            .WithMany(u => u.CreatedLinks)
            .HasForeignKey(x => x.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Slug)
            .IsUnique()
            .HasDatabaseName("UX_RegistrationLinks_Slug");

        builder.HasIndex(x => x.ExpiresAtUtc)
            .HasDatabaseName("IX_RegistrationLinks_ExpiresAtUtc");

        builder.HasIndex(x => x.TournamentId)
            .HasDatabaseName("IX_RegistrationLinks_TournamentId");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class RegistrationConfiguration : IEntityTypeConfiguration<Registration>
{
    public void Configure(EntityTypeBuilder<Registration> builder)
    {
        builder.ToTable("Registrations", table =>
        {
            table.HasCheckConstraint(
                "CK_Registrations_Status",
                "[status] IN ('PENDING', 'APPROVED', 'REJECTED')");
            table.HasCheckConstraint(
                "CK_Registrations_PlayerRole",
                "[player_role] IN ('Batsman', 'Bowler', 'All-Rounder', 'Wicket-Keeper')");
            table.HasCheckConstraint(
                "CK_Registrations_TshirtNumber",
                "[tshirt_number] BETWEEN 0 AND 999");
            table.HasCheckConstraint(
                "CK_Registrations_LowerWaistSize",
                "[lower_waist_size] BETWEEN 20 AND 60");
            table.HasCheckConstraint(
                "CK_Registrations_LowerHeight",
                "[lower_height] BETWEEN 25 AND 50");
        });

        builder.HasKey(x => x.RegistrationId);

        builder.Property(x => x.RegistrationId)
            .HasColumnName("registration_id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.LinkId)
            .HasColumnName("link_id")
            .IsRequired();

        builder.Property(x => x.RegNumber)
            .HasColumnName("reg_number")
            .IsRequired();

        builder.Property(x => x.BelongsFrom)
            .HasColumnName("belongs_from")
            .HasMaxLength(100)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.Taluka)
            .HasColumnName("taluka")
            .HasMaxLength(100)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(100)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.PlayerRole)
            .HasColumnName("player_role")
            .HasMaxLength(20)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.DateOfBirth)
            .HasColumnName("date_of_birth")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(x => x.AgeCategory)
            .HasColumnName("age_category")
            .HasMaxLength(60)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.PlayedBefore)
            .HasColumnName("played_before");

        builder.Property(x => x.ContactNo)
            .HasColumnName("contact_no")
            .HasColumnType("char(10)")
            .IsFixedLength()
            .IsUnicode(false)
            .IsRequired();

        builder.Property(x => x.HasCricHeroes)
            .HasColumnName("has_cricheroes")
            .IsRequired();

        builder.Property(x => x.CricHeroesMobile)
            .HasColumnName("cricheroes_mobile")
            .HasColumnType("char(10)")
            .IsFixedLength()
            .IsUnicode(false);

        builder.Property(x => x.Achievements)
            .HasColumnName("achievements")
            .HasMaxLength(1000)
            .IsUnicode(true);

        builder.Property(x => x.Address)
            .HasColumnName("address")
            .HasMaxLength(300)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.TshirtName)
            .HasColumnName("tshirt_name")
            .HasMaxLength(15)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.TshirtNumber)
            .HasColumnName("tshirt_number")
            .IsRequired();

        builder.Property(x => x.TshirtSize)
            .HasColumnName("tshirt_size")
            .HasMaxLength(16)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.LowerWaistSize)
            .HasColumnName("lower_waist_size")
            .HasColumnType("decimal(4,1)")
            .IsRequired();

        builder.Property(x => x.LowerHeight)
            .HasColumnName("lower_height")
            .HasColumnType("decimal(4,1)")
            .IsRequired();

        builder.Property(x => x.PhotoPath)
            .HasColumnName("photo_path")
            .HasMaxLength(260)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.IdDocPath)
            .HasColumnName("id_doc_path")
            .HasMaxLength(260)
            .IsUnicode(true);

        builder.Property(x => x.ConsentGiven)
            .HasColumnName("consent_given")
            .IsRequired();

        builder.Property(x => x.ConsentAtUtc)
            .HasColumnName("consent_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => RegistrationStatusValues.Parse(v))
            .HasDefaultValue(RegistrationStatus.Pending)
            .HasSentinel((RegistrationStatus)0)
            .IsRequired();

        builder.Property(x => x.ReviewedBy)
            .HasColumnName("reviewed_by");

        builder.Property(x => x.ReviewedAtUtc)
            .HasColumnName("reviewed_at_utc")
            .HasColumnType("datetime2(0)");

        builder.Property(x => x.ReviewReason)
            .HasColumnName("review_reason")
            .HasMaxLength(300)
            .IsUnicode(true);

        builder.Property(x => x.IsDeleted)
            .HasColumnName("is_deleted")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.SubmittedAtUtc)
            .HasColumnName("submitted_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();

        builder.Property(x => x.IpHash)
            .HasColumnName("ip_hash")
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsRequired();

        builder.HasOne(x => x.Link)
            .WithMany(l => l.Registrations)
            .HasForeignKey(x => x.LinkId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Reviewer)
            .WithMany(u => u.ReviewedRegistrations)
            .HasForeignKey(x => x.ReviewedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.LinkId, x.RegNumber })
            .IsUnique()
            .HasDatabaseName("UX_Registrations_LinkId_RegNumber");

        builder.HasIndex(x => new { x.LinkId, x.ContactNo })
            .IsUnique()
            .HasFilter("[is_deleted] = 0")
            .HasDatabaseName("UX_Registrations_LinkId_ContactNo_Active");

        builder.HasIndex(x => new { x.LinkId, x.Status })
            .HasDatabaseName("IX_Registrations_LinkId_Status");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class TournamentConfiguration : IEntityTypeConfiguration<Tournament>
{
    public void Configure(EntityTypeBuilder<Tournament> builder)
    {
        builder.ToTable("Tournaments", table =>
        {
            table.HasCheckConstraint(
                "CK_Tournaments_EditionNumber",
                "[edition_number] >= 1");
            table.HasCheckConstraint(
                "CK_Tournaments_Dates",
                "[end_date] IS NULL OR [start_date] IS NULL OR [end_date] >= [start_date]");
        });

        builder.HasKey(x => x.TournamentId);

        builder.Property(x => x.TournamentId)
            .HasColumnName("tournament_id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(150)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.EditionNumber)
            .HasColumnName("edition_number")
            .HasDefaultValue(1)
            .IsRequired();

        builder.Property(x => x.Venue)
            .HasColumnName("venue")
            .HasMaxLength(200)
            .IsUnicode(true)
            .IsRequired();

        builder.Property(x => x.StartDate)
            .HasColumnName("start_date")
            .HasColumnType("date");

        builder.Property(x => x.EndDate)
            .HasColumnName("end_date")
            .HasColumnType("date");

        builder.Property(x => x.LogoPath)
            .HasColumnName("logo_path")
            .HasMaxLength(260)
            .IsUnicode(true);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("datetime2(0)")
            .IsRequired();
    }
}

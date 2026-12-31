using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class AuctionConfiguration : IEntityTypeConfiguration<Auction>
{
    public void Configure(EntityTypeBuilder<Auction> builder)
    {
        builder.ToTable("Auctions", table =>
        {
            table.HasCheckConstraint("CK_Auctions_Status", "[status] IN ('NOT_STARTED', 'LIVE', 'COMPLETED')");
            table.HasCheckConstraint("CK_Auctions_StartingPoints", "[starting_points] >= 1");
            table.HasCheckConstraint("CK_Auctions_BaseBid", "[base_bid] >= 0");
        });

        builder.HasKey(x => x.AuctionId);
        builder.Property(x => x.AuctionId).HasColumnName("auction_id").ValueGeneratedOnAdd();
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id").IsRequired();
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsUnicode(true).IsRequired();
        builder.Property(x => x.StartingPoints).HasColumnName("starting_points").HasDefaultValue(1000).IsRequired();
        builder.Property(x => x.BaseBid).HasColumnName("base_bid").HasDefaultValue(10).IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(20)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => AuctionStatusValues.Parse(v))
            .HasDefaultValue(AuctionStatus.NotStarted)
            .HasSentinel((AuctionStatus)0)
            .IsRequired();
        builder.Property(x => x.CurrentLotId).HasColumnName("current_lot_id");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime2(0)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("datetime2(0)").IsRequired();

        builder.HasOne(x => x.Tournament)
            .WithMany()
            .HasForeignKey(x => x.TournamentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Creator)
            .WithMany()
            .HasForeignKey(x => x.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.TournamentId)
            .IsUnique()
            .HasDatabaseName("UX_Auctions_TournamentId");
    }
}

public sealed class AuctionTeamConfiguration : IEntityTypeConfiguration<AuctionTeam>
{
    public void Configure(EntityTypeBuilder<AuctionTeam> builder)
    {
        builder.ToTable("AuctionTeams", table =>
        {
            table.HasCheckConstraint("CK_AuctionTeams_StartingPoints", "[starting_points] >= 1");
            table.HasCheckConstraint("CK_AuctionTeams_RemainingPoints", "[remaining_points] >= 0");
        });

        builder.HasKey(x => x.TeamId);
        builder.Property(x => x.TeamId).HasColumnName("team_id").ValueGeneratedOnAdd();
        builder.Property(x => x.AuctionId).HasColumnName("auction_id").IsRequired();
        builder.Property(x => x.TeamName).HasColumnName("team_name").HasMaxLength(100).IsUnicode(true).IsRequired();
        builder.Property(x => x.CaptainName).HasColumnName("captain_name").HasMaxLength(100).IsUnicode(true).IsRequired();
        builder.Property(x => x.CaptainRegistrationId).HasColumnName("captain_registration_id");
        builder.Property(x => x.ColorHex).HasColumnName("color_hex").HasMaxLength(7).IsUnicode(false).HasDefaultValue("#15803d").IsRequired();
        builder.Property(x => x.StartingPoints).HasColumnName("starting_points").IsRequired();
        builder.Property(x => x.RemainingPoints).HasColumnName("remaining_points").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime2(0)").IsRequired();

        builder.HasOne(x => x.Auction)
            .WithMany(a => a.Teams)
            .HasForeignKey(x => x.AuctionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CaptainRegistration)
            .WithMany()
            .HasForeignKey(x => x.CaptainRegistrationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AuctionId, x.TeamName })
            .IsUnique()
            .HasDatabaseName("UX_AuctionTeams_AuctionId_TeamName");

        builder.HasIndex(x => new { x.AuctionId, x.CaptainRegistrationId })
            .IsUnique()
            .HasFilter("[captain_registration_id] IS NOT NULL")
            .HasDatabaseName("UX_AuctionTeams_AuctionId_CaptainRegId");
    }
}

public sealed class AuctionLotConfiguration : IEntityTypeConfiguration<AuctionLot>
{
    public void Configure(EntityTypeBuilder<AuctionLot> builder)
    {
        builder.ToTable("AuctionLots", table =>
        {
            table.HasCheckConstraint("CK_AuctionLots_Status", "[status] IN ('IN_BOWL', 'SOLD', 'UNSOLD')");
            table.HasCheckConstraint("CK_AuctionLots_SoldPrice", "[sold_price] IS NULL OR [sold_price] >= 0");
            table.HasCheckConstraint("CK_AuctionLots_RoundNumber", "[round_number] >= 1");
        });

        builder.HasKey(x => x.LotId);
        builder.Property(x => x.LotId).HasColumnName("lot_id").ValueGeneratedOnAdd();
        builder.Property(x => x.AuctionId).HasColumnName("auction_id").IsRequired();
        builder.Property(x => x.RegistrationId).HasColumnName("registration_id").IsRequired();
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => AuctionLotStatusValues.Parse(v))
            .HasDefaultValue(AuctionLotStatus.InBowl)
            .HasSentinel((AuctionLotStatus)0)
            .IsRequired();
        builder.Property(x => x.SoldToTeamId).HasColumnName("sold_to_team_id");
        builder.Property(x => x.SoldPrice).HasColumnName("sold_price");
        builder.Property(x => x.SoldAtUtc).HasColumnName("sold_at_utc").HasColumnType("datetime2(0)");
        builder.Property(x => x.RoundNumber).HasColumnName("round_number").HasDefaultValue(1).IsRequired();
        builder.Property(x => x.SaleOrder).HasColumnName("sale_order");

        builder.HasOne(x => x.Auction)
            .WithMany(a => a.Lots)
            .HasForeignKey(x => x.AuctionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Registration)
            .WithMany()
            .HasForeignKey(x => x.RegistrationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.SoldToTeam)
            .WithMany(t => t.SoldLots)
            .HasForeignKey(x => x.SoldToTeamId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AuctionId, x.RegistrationId })
            .IsUnique()
            .HasDatabaseName("UX_AuctionLots_AuctionId_RegistrationId");

        builder.HasIndex(x => new { x.AuctionId, x.Status })
            .HasDatabaseName("IX_AuctionLots_AuctionId_Status");
    }
}

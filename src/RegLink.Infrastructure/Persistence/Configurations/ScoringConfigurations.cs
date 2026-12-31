using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Infrastructure.Persistence.Configurations;

public sealed class CricketMatchConfiguration : IEntityTypeConfiguration<CricketMatch>
{
    public void Configure(EntityTypeBuilder<CricketMatch> builder)
    {
        builder.ToTable("Matches", table =>
        {
            table.HasCheckConstraint("CK_Matches_Status", "[status] IN ('SCHEDULED', 'LIVE', 'COMPLETED')");
            table.HasCheckConstraint("CK_Matches_Overs", "[overs_per_innings] BETWEEN 1 AND 50");
            table.HasCheckConstraint("CK_Matches_TossDecision", "[toss_decision] IS NULL OR [toss_decision] IN ('BAT', 'BOWL')");
            table.HasCheckConstraint("CK_Matches_DiffTeams", "[team_a_id] <> [team_b_id]");
            table.HasCheckConstraint("CK_Matches_CurrentInnings", "[current_innings_no] IN (1, 2)");
        });

        builder.HasKey(x => x.MatchId);
        builder.Property(x => x.MatchId).HasColumnName("match_id").ValueGeneratedOnAdd();
        builder.Property(x => x.TournamentId).HasColumnName("tournament_id").IsRequired();
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsUnicode(true).IsRequired();
        builder.Property(x => x.PublicCode).HasColumnName("public_code").HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(x => x.TeamAId).HasColumnName("team_a_id").IsRequired();
        builder.Property(x => x.TeamBId).HasColumnName("team_b_id").IsRequired();
        builder.Property(x => x.OversPerInnings).HasColumnName("overs_per_innings").HasDefaultValue(10).IsRequired();
        builder.Property(x => x.Venue).HasColumnName("venue").HasMaxLength(160).IsUnicode(true).IsRequired();
        builder.Property(x => x.ScheduledAtUtc).HasColumnName("scheduled_at_utc").HasColumnType("datetime2(0)");
        builder.Property(x => x.TossWinnerTeamId).HasColumnName("toss_winner_team_id");
        builder.Property(x => x.TossDecision)
            .HasColumnName("toss_decision")
            .HasMaxLength(10)
            .IsUnicode(false)
            .HasConversion(
                v => v.HasValue ? v.Value.ToDbValue() : null,
                v => v != null ? TossDecisionValues.Parse(v) : null);
        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => MatchStatusValues.Parse(v))
            .HasDefaultValue(MatchStatus.Scheduled)
            .HasSentinel((MatchStatus)0)
            .IsRequired();
        builder.Property(x => x.CurrentInningsNo).HasColumnName("current_innings_no").HasDefaultValue(1).IsRequired();
        builder.Property(x => x.WinnerTeamId).HasColumnName("winner_team_id");
        builder.Property(x => x.ResultText).HasColumnName("result_text").HasMaxLength(200).IsUnicode(true);
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime2(0)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").HasColumnType("datetime2(0)").IsRequired();

        builder.HasOne(x => x.Tournament).WithMany().HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TeamA).WithMany().HasForeignKey(x => x.TeamAId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TeamB).WithMany().HasForeignKey(x => x.TeamBId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TossWinnerTeam).WithMany().HasForeignKey(x => x.TossWinnerTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.WinnerTeam).WithMany().HasForeignKey(x => x.WinnerTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Creator).WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.PublicCode).IsUnique().HasDatabaseName("UX_Matches_PublicCode");
        builder.HasIndex(x => new { x.TournamentId, x.Status }).HasDatabaseName("IX_Matches_TournamentId_Status");
    }
}

public sealed class MatchInningsConfiguration : IEntityTypeConfiguration<MatchInnings>
{
    public void Configure(EntityTypeBuilder<MatchInnings> builder)
    {
        builder.ToTable("MatchInnings", table =>
        {
            table.HasCheckConstraint("CK_MatchInnings_No", "[innings_no] IN (1, 2)");
            table.HasCheckConstraint("CK_MatchInnings_Runs", "[runs] >= 0");
            table.HasCheckConstraint("CK_MatchInnings_Wickets", "[wickets] >= 0");
            table.HasCheckConstraint("CK_MatchInnings_Balls", "[legal_balls] >= 0");
            table.HasCheckConstraint("CK_MatchInnings_MaxWickets", "[max_wickets] BETWEEN 1 AND 15");
        });

        builder.HasKey(x => x.InningsId);
        builder.Property(x => x.InningsId).HasColumnName("innings_id").ValueGeneratedOnAdd();
        builder.Property(x => x.MatchId).HasColumnName("match_id").IsRequired();
        builder.Property(x => x.InningsNo).HasColumnName("innings_no").IsRequired();
        builder.Property(x => x.BattingTeamId).HasColumnName("batting_team_id").IsRequired();
        builder.Property(x => x.BowlingTeamId).HasColumnName("bowling_team_id").IsRequired();
        builder.Property(x => x.Runs).HasColumnName("runs").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.Wickets).HasColumnName("wickets").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.LegalBalls).HasColumnName("legal_balls").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.Extras).HasColumnName("extras").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.TargetRuns).HasColumnName("target_runs");
        builder.Property(x => x.MaxWickets).HasColumnName("max_wickets").HasDefaultValue(10).IsRequired();
        builder.Property(x => x.IsCompleted).HasColumnName("is_completed").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.StrikerRegId).HasColumnName("striker_reg_id");
        builder.Property(x => x.NonStrikerRegId).HasColumnName("non_striker_reg_id");
        builder.Property(x => x.BowlerRegId).HasColumnName("bowler_reg_id");

        builder.HasOne(x => x.Match).WithMany(m => m.Innings).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BattingTeam).WithMany().HasForeignKey(x => x.BattingTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BowlingTeam).WithMany().HasForeignKey(x => x.BowlingTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Striker).WithMany().HasForeignKey(x => x.StrikerRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.NonStriker).WithMany().HasForeignKey(x => x.NonStrikerRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Bowler).WithMany().HasForeignKey(x => x.BowlerRegId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.MatchId, x.InningsNo }).IsUnique().HasDatabaseName("UX_MatchInnings_MatchId_No");
    }
}

public sealed class BallEventConfiguration : IEntityTypeConfiguration<BallEvent>
{
    public void Configure(EntityTypeBuilder<BallEvent> builder)
    {
        builder.ToTable("BallEvents", table =>
        {
            table.HasCheckConstraint("CK_BallEvents_ExtraType", "[extra_type] IN ('NONE', 'WIDE', 'NO_BALL', 'BYE', 'LEG_BYE')");
            table.HasCheckConstraint("CK_BallEvents_WicketType", "[wicket_type] IN ('NONE', 'BOWLED', 'CAUGHT', 'LBW', 'RUN_OUT', 'STUMPED', 'HIT_WICKET', 'RETIRED_OUT')");
            table.HasCheckConstraint("CK_BallEvents_RunsOffBat", "[runs_off_bat] BETWEEN 0 AND 12");
            table.HasCheckConstraint("CK_BallEvents_ExtraRuns", "[extra_runs] BETWEEN 0 AND 12");
        });

        builder.HasKey(x => x.BallId);
        builder.Property(x => x.BallId).HasColumnName("ball_id").ValueGeneratedOnAdd();
        builder.Property(x => x.InningsId).HasColumnName("innings_id").IsRequired();
        builder.Property(x => x.SequenceNo).HasColumnName("sequence_no").IsRequired();
        builder.Property(x => x.OverNo).HasColumnName("over_no").IsRequired();
        builder.Property(x => x.BallInOver).HasColumnName("ball_in_over").IsRequired();
        builder.Property(x => x.StrikerRegId).HasColumnName("striker_reg_id").IsRequired();
        builder.Property(x => x.NonStrikerRegId).HasColumnName("non_striker_reg_id").IsRequired();
        builder.Property(x => x.BowlerRegId).HasColumnName("bowler_reg_id").IsRequired();
        builder.Property(x => x.RunsOffBat).HasColumnName("runs_off_bat").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.ExtraType)
            .HasColumnName("extra_type")
            .HasMaxLength(16)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => ExtraTypeValues.Parse(v))
            .HasDefaultValue(ExtraType.None)
            .HasSentinel((ExtraType)(-1))
            .IsRequired();
        builder.Property(x => x.ExtraRuns).HasColumnName("extra_runs").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.IsLegalBall).HasColumnName("is_legal_ball").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.IsWicket).HasColumnName("is_wicket").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.WicketType)
            .HasColumnName("wicket_type")
            .HasMaxLength(20)
            .IsUnicode(false)
            .HasConversion(v => v.ToDbValue(), v => WicketTypeValues.Parse(v))
            .HasDefaultValue(WicketType.None)
            .HasSentinel((WicketType)(-1))
            .IsRequired();
        builder.Property(x => x.DismissedRegId).HasColumnName("dismissed_reg_id");
        builder.Property(x => x.FielderRegId).HasColumnName("fielder_reg_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("datetime2(0)").IsRequired();

        builder.HasOne(x => x.Innings).WithMany(i => i.Balls).HasForeignKey(x => x.InningsId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Striker).WithMany().HasForeignKey(x => x.StrikerRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.NonStriker).WithMany().HasForeignKey(x => x.NonStrikerRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Bowler).WithMany().HasForeignKey(x => x.BowlerRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Dismissed).WithMany().HasForeignKey(x => x.DismissedRegId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fielder).WithMany().HasForeignKey(x => x.FielderRegId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InningsId, x.SequenceNo }).IsUnique().HasDatabaseName("UX_BallEvents_InningsId_Seq");
    }
}

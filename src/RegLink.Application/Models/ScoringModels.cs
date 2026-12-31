using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed class CreateMatchInput
{
    public int TournamentId { get; set; }
    public int TeamAId { get; set; }
    public int TeamBId { get; set; }
    public int OversPerInnings { get; set; } = 10;
    public string? Title { get; set; }
    public string? Venue { get; set; }
    public DateTime? ScheduledAtIst { get; set; }
}

public sealed class GenerateFixturesInput
{
    public int TournamentId { get; set; }
    public RegLink.Domain.Helpers.FixtureFormat Format { get; set; } = RegLink.Domain.Helpers.FixtureFormat.RoundRobin;
    public int OversPerInnings { get; set; } = 6;
    public DateTime? FirstMatchStartIst { get; set; }
    public int SlotMinutes { get; set; } = 60;
    public bool ShuffleTeams { get; set; }
    public string? Venue { get; set; }
}

public sealed class StartMatchInput
{
    public int TossWinnerTeamId { get; set; }
    public TossDecision TossDecision { get; set; } = TossDecision.Bat;
}

public sealed class SetCreaseInput
{
    public long? StrikerRegId { get; set; }
    public long? NonStrikerRegId { get; set; }
    public long? BowlerRegId { get; set; }
}

public sealed class RecordBallInput
{
    public int RunsOffBat { get; set; }
    public ExtraType ExtraType { get; set; } = ExtraType.None;
    public int ExtraRuns { get; set; }
    public bool IsWicket { get; set; }
    public WicketType WicketType { get; set; } = WicketType.None;
    public long? DismissedRegId { get; set; }
    public long? FielderRegId { get; set; }
}

public sealed record MatchListItem(
    int MatchId,
    int TournamentId,
    string TournamentName,
    string Title,
    string PublicCode,
    string TeamAName,
    string TeamAColor,
    string TeamBName,
    string TeamBColor,
    int OversPerInnings,
    string Venue,
    MatchStatus Status,
    string? Innings1Summary,
    string? Innings2Summary,
    string? ResultText,
    string? ScheduledIst);

public sealed record SquadPlayerOption(
    long RegistrationId,
    int RegNumber,
    string FullName,
    string PlayerRole,
    bool IsCaptain,
    bool IsOut);

public sealed record BallChipItem(
    long BallId,
    int SequenceNo,
    int OverNo,
    int BallInOver,
    string Label,
    string Tone,
    int TotalRuns,
    bool IsWicket,
    bool IsLegalBall);

public sealed record BatterScoreRow(
    long RegistrationId,
    string Name,
    bool IsOnStrike,
    bool IsAtCrease,
    bool IsOut,
    string DismissalText,
    int Runs,
    int Balls,
    int Fours,
    int Sixes,
    decimal StrikeRate);

public sealed record BowlerScoreRow(
    long RegistrationId,
    string Name,
    bool IsCurrent,
    string Overs,
    int Maidens,
    int Runs,
    int Wickets,
    decimal Economy);

public sealed record FallOfWicketItem(
    int WicketNo,
    int Runs,
    string OverLabel,
    string PlayerName);

public sealed record InningsScorecardState(
    long InningsId,
    int InningsNo,
    int BattingTeamId,
    string BattingTeamName,
    string BattingTeamColor,
    int BowlingTeamId,
    string BowlingTeamName,
    string BowlingTeamColor,
    int Runs,
    int Wickets,
    int LegalBalls,
    string Overs,
    int Extras,
    int? TargetRuns,
    int MaxWickets,
    bool IsCompleted,
    decimal RunRate,
    long? StrikerRegId,
    long? NonStrikerRegId,
    long? BowlerRegId,
    IReadOnlyList<BatterScoreRow> Batters,
    IReadOnlyList<BowlerScoreRow> Bowlers,
    IReadOnlyList<FallOfWicketItem> FallOfWickets,
    IReadOnlyList<BallChipItem> CurrentOverBalls,
    IReadOnlyList<BallChipItem> RecentBalls);

public sealed record LiveMatchState(
    int MatchId,
    int TournamentId,
    string TournamentName,
    string Title,
    string PublicCode,
    int TeamAId,
    string TeamAName,
    string TeamAColor,
    int TeamBId,
    string TeamBName,
    string TeamBColor,
    int OversPerInnings,
    string Venue,
    MatchStatus Status,
    string? TossSummary,
    int CurrentInningsNo,
    int? WinnerTeamId,
    string? ResultText,
    int? RunsNeeded,
    int? BallsRemaining,
    decimal? RequiredRunRate,
    bool NeedsNewBatter,
    bool NeedsNewBowler,
    bool NeedsOpeners,
    string? LastBallEvent,
    InningsScorecardState? Innings1,
    InningsScorecardState? Innings2,
    IReadOnlyList<SquadPlayerOption> BattingSquad,
    IReadOnlyList<SquadPlayerOption> BowlingSquad);

public sealed record ScoringActionResult(
    bool Succeeded,
    string? ErrorMessage = null,
    string? EventBanner = null,
    LiveMatchState? State = null);

public sealed record StandingsTeamRow(
    int TeamId,
    string TeamName,
    string TeamColor,
    string CaptainName,
    int Played,
    int Won,
    int Lost,
    int Tied,
    int Points,
    decimal NetRunRate);

public sealed record PlayerLeaderboardRow(
    long RegistrationId,
    string PlayerName,
    string TeamName,
    string TeamColor,
    int Matches,
    int Value,
    string ExtraStat);

public sealed record TournamentStandingsViewModel(
    int TournamentId,
    string TournamentName,
    IReadOnlyList<StandingsTeamRow> PointsTable,
    IReadOnlyList<PlayerLeaderboardRow> OrangeCap,
    IReadOnlyList<PlayerLeaderboardRow> PurpleCap);

public sealed record ScoringTeamPickerItem(
    int TeamId,
    int TournamentId,
    string TeamName,
    string ColorHex,
    int SquadSize);

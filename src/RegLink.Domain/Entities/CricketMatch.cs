using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class CricketMatch
{
    public int MatchId { get; set; }
    public int TournamentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string PublicCode { get; set; } = string.Empty;
    public int TeamAId { get; set; }
    public int TeamBId { get; set; }
    public int OversPerInnings { get; set; } = 10;
    public string Venue { get; set; } = string.Empty;
    public DateTime? ScheduledAtUtc { get; set; }
    public int? TossWinnerTeamId { get; set; }
    public TossDecision? TossDecision { get; set; }
    public MatchStatus Status { get; set; } = MatchStatus.Scheduled;
    public int CurrentInningsNo { get; set; } = 1;
    public int? WinnerTeamId { get; set; }
    public string? ResultText { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Tournament Tournament { get; set; } = null!;
    public AuctionTeam TeamA { get; set; } = null!;
    public AuctionTeam TeamB { get; set; } = null!;
    public AuctionTeam? TossWinnerTeam { get; set; }
    public AuctionTeam? WinnerTeam { get; set; }
    public AdminUser Creator { get; set; } = null!;
    public ICollection<MatchInnings> Innings { get; set; } = new List<MatchInnings>();
}

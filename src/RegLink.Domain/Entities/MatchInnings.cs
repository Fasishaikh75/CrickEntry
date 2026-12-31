namespace RegLink.Domain.Entities;

public class MatchInnings
{
    public long InningsId { get; set; }
    public int MatchId { get; set; }
    public int InningsNo { get; set; } = 1;
    public int BattingTeamId { get; set; }
    public int BowlingTeamId { get; set; }
    public int Runs { get; set; }
    public int Wickets { get; set; }
    public int LegalBalls { get; set; }
    public int Extras { get; set; }
    public int? TargetRuns { get; set; }
    public int MaxWickets { get; set; } = 10;
    public bool IsCompleted { get; set; }
    public long? StrikerRegId { get; set; }
    public long? NonStrikerRegId { get; set; }
    public long? BowlerRegId { get; set; }

    public CricketMatch Match { get; set; } = null!;
    public AuctionTeam BattingTeam { get; set; } = null!;
    public AuctionTeam BowlingTeam { get; set; } = null!;
    public Registration? Striker { get; set; }
    public Registration? NonStriker { get; set; }
    public Registration? Bowler { get; set; }
    public ICollection<BallEvent> Balls { get; set; } = new List<BallEvent>();
}

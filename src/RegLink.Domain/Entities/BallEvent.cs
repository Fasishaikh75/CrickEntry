using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class BallEvent
{
    public long BallId { get; set; }
    public long InningsId { get; set; }
    public int SequenceNo { get; set; }
    public int OverNo { get; set; }
    public int BallInOver { get; set; }
    public long StrikerRegId { get; set; }
    public long NonStrikerRegId { get; set; }
    public long BowlerRegId { get; set; }
    public int RunsOffBat { get; set; }
    public ExtraType ExtraType { get; set; } = ExtraType.None;
    public int ExtraRuns { get; set; }
    public bool IsLegalBall { get; set; } = true;
    public bool IsWicket { get; set; }
    public WicketType WicketType { get; set; } = WicketType.None;
    public long? DismissedRegId { get; set; }
    public long? FielderRegId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public MatchInnings Innings { get; set; } = null!;
    public Registration Striker { get; set; } = null!;
    public Registration NonStriker { get; set; } = null!;
    public Registration Bowler { get; set; } = null!;
    public Registration? Dismissed { get; set; }
    public Registration? Fielder { get; set; }
}

namespace RegLink.Domain.Enums;

public enum MatchStatus
{
    Scheduled = 1,
    Live = 2,
    Completed = 3
}

public static class MatchStatusValues
{
    public const string Scheduled = "SCHEDULED";
    public const string Live = "LIVE";
    public const string Completed = "COMPLETED";

    public static string ToDbValue(this MatchStatus status) => status switch
    {
        MatchStatus.Scheduled => Scheduled,
        MatchStatus.Live => Live,
        MatchStatus.Completed => Completed,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static MatchStatus Parse(string value) => value.ToUpperInvariant() switch
    {
        Scheduled => MatchStatus.Scheduled,
        Live => MatchStatus.Live,
        Completed => MatchStatus.Completed,
        _ => throw new ArgumentException($"Unknown match status '{value}'.", nameof(value))
    };

    public static string Display(this MatchStatus status) => status switch
    {
        MatchStatus.Scheduled => "Scheduled",
        MatchStatus.Live => "Live",
        MatchStatus.Completed => "Completed",
        _ => status.ToString()
    };
}

public enum TossDecision
{
    Bat = 1,
    Bowl = 2
}

public static class TossDecisionValues
{
    public const string Bat = "BAT";
    public const string Bowl = "BOWL";

    public static string ToDbValue(this TossDecision decision) => decision switch
    {
        TossDecision.Bat => Bat,
        TossDecision.Bowl => Bowl,
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };

    public static TossDecision Parse(string value) => value.ToUpperInvariant() switch
    {
        Bat => TossDecision.Bat,
        Bowl => TossDecision.Bowl,
        _ => throw new ArgumentException($"Unknown toss decision '{value}'.", nameof(value))
    };

    public static string Display(this TossDecision decision) => decision switch
    {
        TossDecision.Bat => "Bat",
        TossDecision.Bowl => "Bowl",
        _ => decision.ToString()
    };
}

public enum ExtraType
{
    None = 0,
    Wide = 1,
    NoBall = 2,
    Bye = 3,
    LegBye = 4
}

public static class ExtraTypeValues
{
    public const string None = "NONE";
    public const string Wide = "WIDE";
    public const string NoBall = "NO_BALL";
    public const string Bye = "BYE";
    public const string LegBye = "LEG_BYE";

    public static string ToDbValue(this ExtraType type) => type switch
    {
        ExtraType.None => None,
        ExtraType.Wide => Wide,
        ExtraType.NoBall => NoBall,
        ExtraType.Bye => Bye,
        ExtraType.LegBye => LegBye,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static ExtraType Parse(string value) => value.ToUpperInvariant() switch
    {
        None => ExtraType.None,
        Wide => ExtraType.Wide,
        NoBall => ExtraType.NoBall,
        Bye => ExtraType.Bye,
        LegBye => ExtraType.LegBye,
        _ => throw new ArgumentException($"Unknown extra type '{value}'.", nameof(value))
    };

    public static bool IsLegalDelivery(this ExtraType type) =>
        type is not (ExtraType.Wide or ExtraType.NoBall);
}

public enum WicketType
{
    None = 0,
    Bowled = 1,
    Caught = 2,
    Lbw = 3,
    RunOut = 4,
    Stumped = 5,
    HitWicket = 6,
    RetiredOut = 7
}

public static class WicketTypeValues
{
    public const string None = "NONE";
    public const string Bowled = "BOWLED";
    public const string Caught = "CAUGHT";
    public const string Lbw = "LBW";
    public const string RunOut = "RUN_OUT";
    public const string Stumped = "STUMPED";
    public const string HitWicket = "HIT_WICKET";
    public const string RetiredOut = "RETIRED_OUT";

    public static string ToDbValue(this WicketType type) => type switch
    {
        WicketType.None => None,
        WicketType.Bowled => Bowled,
        WicketType.Caught => Caught,
        WicketType.Lbw => Lbw,
        WicketType.RunOut => RunOut,
        WicketType.Stumped => Stumped,
        WicketType.HitWicket => HitWicket,
        WicketType.RetiredOut => RetiredOut,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static WicketType Parse(string value) => value.ToUpperInvariant() switch
    {
        None => WicketType.None,
        Bowled => WicketType.Bowled,
        Caught => WicketType.Caught,
        Lbw => WicketType.Lbw,
        RunOut => WicketType.RunOut,
        Stumped => WicketType.Stumped,
        HitWicket => WicketType.HitWicket,
        RetiredOut => WicketType.RetiredOut,
        _ => throw new ArgumentException($"Unknown wicket type '{value}'.", nameof(value))
    };

    public static string ShortLabel(this WicketType type) => type switch
    {
        WicketType.Bowled => "b",
        WicketType.Caught => "c",
        WicketType.Lbw => "lbw b",
        WicketType.RunOut => "run out",
        WicketType.Stumped => "st",
        WicketType.HitWicket => "hit wicket b",
        WicketType.RetiredOut => "retired out",
        _ => ""
    };

    public static string Display(this WicketType type) => type switch
    {
        WicketType.None => "None",
        WicketType.Bowled => "Bowled",
        WicketType.Caught => "Caught",
        WicketType.Lbw => "LBW",
        WicketType.RunOut => "Run Out",
        WicketType.Stumped => "Stumped",
        WicketType.HitWicket => "Hit Wicket",
        WicketType.RetiredOut => "Retired Out",
        _ => type.ToString()
    };

    public static bool CreditsBowler(this WicketType type) =>
        type is WicketType.Bowled or WicketType.Caught or WicketType.Lbw or WicketType.Stumped or WicketType.HitWicket;
}

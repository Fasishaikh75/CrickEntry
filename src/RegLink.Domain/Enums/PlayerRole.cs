namespace RegLink.Domain.Enums;

public enum PlayerRole
{
    Batsman = 1,
    Bowler = 2,
    AllRounder = 3,
    WicketKeeper = 4
}

public static class PlayerRoleValues
{
    public const string Batsman = "Batsman";
    public const string Bowler = "Bowler";
    public const string AllRounder = "All-Rounder";
    public const string WicketKeeper = "Wicket-Keeper";

    public static IReadOnlyList<string> All { get; } = [Batsman, Bowler, AllRounder, WicketKeeper];

    public static string ToDbValue(this PlayerRole role) => role switch
    {
        PlayerRole.Batsman => Batsman,
        PlayerRole.Bowler => Bowler,
        PlayerRole.AllRounder => AllRounder,
        PlayerRole.WicketKeeper => WicketKeeper,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown player role.")
    };

    public static PlayerRole Parse(string value) => value switch
    {
        Batsman => PlayerRole.Batsman,
        Bowler => PlayerRole.Bowler,
        AllRounder => PlayerRole.AllRounder,
        WicketKeeper => PlayerRole.WicketKeeper,
        _ => throw new ArgumentException($"Unknown player role '{value}'.", nameof(value))
    };
}

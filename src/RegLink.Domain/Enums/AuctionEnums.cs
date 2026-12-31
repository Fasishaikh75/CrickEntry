namespace RegLink.Domain.Enums;

public enum AuctionStatus
{
    NotStarted = 1,
    Live = 2,
    Completed = 3
}

public static class AuctionStatusValues
{
    public const string NotStarted = "NOT_STARTED";
    public const string Live = "LIVE";
    public const string Completed = "COMPLETED";

    public static string ToDbValue(this AuctionStatus status) => status switch
    {
        AuctionStatus.NotStarted => NotStarted,
        AuctionStatus.Live => Live,
        AuctionStatus.Completed => Completed,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static AuctionStatus Parse(string value) => value.ToUpperInvariant() switch
    {
        NotStarted => AuctionStatus.NotStarted,
        Live => AuctionStatus.Live,
        Completed => AuctionStatus.Completed,
        _ => throw new ArgumentException($"Unknown auction status '{value}'.", nameof(value))
    };

    public static string Display(this AuctionStatus status) => status switch
    {
        AuctionStatus.NotStarted => "Not Started",
        AuctionStatus.Live => "Live",
        AuctionStatus.Completed => "Completed",
        _ => status.ToString()
    };
}

public enum AuctionLotStatus
{
    InBowl = 1,
    Sold = 2,
    Unsold = 3
}

public static class AuctionLotStatusValues
{
    public const string InBowl = "IN_BOWL";
    public const string Sold = "SOLD";
    public const string Unsold = "UNSOLD";

    public static string ToDbValue(this AuctionLotStatus status) => status switch
    {
        AuctionLotStatus.InBowl => InBowl,
        AuctionLotStatus.Sold => Sold,
        AuctionLotStatus.Unsold => Unsold,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static AuctionLotStatus Parse(string value) => value.ToUpperInvariant() switch
    {
        InBowl => AuctionLotStatus.InBowl,
        Sold => AuctionLotStatus.Sold,
        Unsold => AuctionLotStatus.Unsold,
        _ => throw new ArgumentException($"Unknown auction lot status '{value}'.", nameof(value))
    };
}

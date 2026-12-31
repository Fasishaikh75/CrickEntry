namespace RegLink.Domain.Entities;

public class AuctionTeam
{
    public int TeamId { get; set; }
    public int AuctionId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string CaptainName { get; set; } = string.Empty;
    public long? CaptainRegistrationId { get; set; }
    public string ColorHex { get; set; } = "#15803d";
    public int StartingPoints { get; set; }
    public int RemainingPoints { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Auction Auction { get; set; } = null!;
    public Registration? CaptainRegistration { get; set; }
    public ICollection<AuctionLot> SoldLots { get; set; } = new List<AuctionLot>();
}

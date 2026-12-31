using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class AuctionLot
{
    public long LotId { get; set; }
    public int AuctionId { get; set; }
    public long RegistrationId { get; set; }
    public AuctionLotStatus Status { get; set; } = AuctionLotStatus.InBowl;
    public int? SoldToTeamId { get; set; }
    public int? SoldPrice { get; set; }
    public DateTime? SoldAtUtc { get; set; }
    public int RoundNumber { get; set; } = 1;
    public int? SaleOrder { get; set; }

    public Auction Auction { get; set; } = null!;
    public Registration Registration { get; set; } = null!;
    public AuctionTeam? SoldToTeam { get; set; }
}

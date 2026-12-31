using RegLink.Domain.Enums;

namespace RegLink.Domain.Entities;

public class Auction
{
    public int AuctionId { get; set; }
    public int TournamentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int StartingPoints { get; set; } = 1000;
    public int BaseBid { get; set; } = 10;
    public AuctionStatus Status { get; set; } = AuctionStatus.NotStarted;
    public long? CurrentLotId { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Tournament Tournament { get; set; } = null!;
    public AdminUser Creator { get; set; } = null!;
    public ICollection<AuctionTeam> Teams { get; set; } = new List<AuctionTeam>();
    public ICollection<AuctionLot> Lots { get; set; } = new List<AuctionLot>();
}

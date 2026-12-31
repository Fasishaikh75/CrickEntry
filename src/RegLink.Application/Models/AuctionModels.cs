using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed class CreateAuctionInput
{
    public int TournamentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int StartingPoints { get; set; } = 1000;
    public int BaseBid { get; set; } = 10;
    public bool ApprovedOnly { get; set; }
}

public sealed class AuctionSettingsInput
{
    public string Title { get; set; } = string.Empty;
    public int StartingPoints { get; set; } = 1000;
    public int BaseBid { get; set; } = 10;
}

public sealed class AuctionTeamInput
{
    public int? TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public long? CaptainRegistrationId { get; set; }
    public string? CaptainName { get; set; }
    public string ColorHex { get; set; } = "#15803d";
}

public sealed record AvailableCaptainOption(
    long RegistrationId,
    int RegNumber,
    string FullName,
    string PlayerRole,
    string City);

public sealed record AuctionListItem(
    int AuctionId,
    int TournamentId,
    string TournamentName,
    int EditionNumber,
    string Title,
    AuctionStatus Status,
    int StartingPoints,
    int BaseBid,
    int TeamCount,
    int InBowlCount,
    int SoldCount,
    int UnsoldCount);

public sealed record AuctionTeamSummary(
    int TeamId,
    string TeamName,
    string CaptainName,
    string ColorHex,
    int StartingPoints,
    int RemainingPoints,
    int PlayersBought,
    int PointsSpent,
    long? CaptainRegistrationId = null);

public sealed record AuctionPlayerCard(
    long LotId,
    long RegistrationId,
    int RegNumber,
    string FullName,
    string PlayerRole,
    string City,
    int Age,
    string AgeCategory,
    string TshirtName,
    int TshirtNumber,
    string? Achievements,
    bool? PlayedBefore,
    int RoundNumber,
    string PhotoUrl);

public sealed record AuctionLastSaleInfo(
    long LotId,
    string PlayerName,
    int RegNumber,
    string TeamName,
    string TeamColor,
    int SoldPrice);

public sealed record AuctionSetupViewModel(
    int AuctionId,
    int TournamentId,
    string TournamentName,
    int EditionNumber,
    bool TournamentHasLogo,
    string Title,
    AuctionStatus Status,
    int StartingPoints,
    int BaseBid,
    int InBowlCount,
    int SoldCount,
    int UnsoldCount,
    int AvailableUnaddedPlayers,
    IReadOnlyList<AuctionTeamSummary> Teams,
    IReadOnlyList<AvailableCaptainOption> AvailableCaptains);

public sealed record AuctionLiveState(
    int AuctionId,
    int TournamentId,
    string TournamentName,
    bool TournamentHasLogo,
    string Title,
    AuctionStatus Status,
    int StartingPoints,
    int BaseBid,
    int InBowlCount,
    int SoldCount,
    int UnsoldCount,
    int CurrentRound,
    AuctionPlayerCard? CurrentLot,
    AuctionLastSaleInfo? LastSale,
    IReadOnlyList<AuctionTeamSummary> Teams);

public sealed record AuctionSoldRow(
    long LotId,
    long RegistrationId,
    int RegNumber,
    string FullName,
    string PlayerRole,
    string City,
    int Age,
    int? TeamId,
    string? TeamName,
    string? TeamColor,
    int? SoldPrice,
    DateTime? SoldAtUtc,
    int RoundNumber,
    AuctionLotStatus Status,
    bool IsCaptain = false);

public sealed record AuctionSquadViewModel(
    AuctionTeamSummary Team,
    IReadOnlyList<AuctionSoldRow> Players);

public sealed record AuctionResultsViewModel(
    int AuctionId,
    int TournamentId,
    string TournamentName,
    string Title,
    AuctionStatus Status,
    int StartingPoints,
    int InBowlCount,
    int SoldCount,
    int UnsoldCount,
    int TotalPointsSpent,
    IReadOnlyList<AuctionSquadViewModel> Squads,
    IReadOnlyList<AuctionSoldRow> SoldPlayers,
    IReadOnlyList<AuctionSoldRow> UnsoldPlayers);

public sealed record AuctionActionResult(
    bool Succeeded,
    string? ErrorMessage = null,
    AuctionLiveState? State = null,
    AuctionPlayerCard? PickedPlayer = null,
    AuctionLastSaleInfo? SaleInfo = null,
    int AffectedCount = 0);

using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed partial class AuctionService(
    RegLinkDbContext db,
    IAuditService audit) : IAuctionService
{
    public async Task<IReadOnlyList<AuctionListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await db.Auctions
            .AsNoTracking()
            .Include(a => a.Tournament)
            .OrderByDescending(a => a.UpdatedAtUtc)
            .Select(a => new AuctionListItem(
                a.AuctionId,
                a.TournamentId,
                a.Tournament.Name,
                a.Tournament.EditionNumber,
                a.Title,
                a.Status,
                a.StartingPoints,
                a.BaseBid,
                a.Teams.Count,
                a.Lots.Count(l => l.Status == AuctionLotStatus.InBowl),
                a.Lots.Count(l => l.Status == AuctionLotStatus.Sold),
                a.Lots.Count(l => l.Status == AuctionLotStatus.Unsold)))
            .ToListAsync(cancellationToken);
    }

    public Task<int?> GetAuctionIdByTournamentAsync(int tournamentId, CancellationToken cancellationToken = default)
    {
        return db.Auctions
            .AsNoTracking()
            .Where(a => a.TournamentId == tournamentId)
            .Select(a => (int?)a.AuctionId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(OperationResult Result, int? AuctionId)> CreateOrOpenForTournamentAsync(
        CreateAuctionInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var existingId = await GetAuctionIdByTournamentAsync(input.TournamentId, cancellationToken);
        if (existingId.HasValue)
        {
            return (OperationResult.Ok(), existingId.Value);
        }

        var tournament = await db.Tournaments
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TournamentId == input.TournamentId, cancellationToken);

        if (tournament is null)
        {
            return (OperationResult.Fail("Please select a valid tournament."), null);
        }

        if (input.StartingPoints is < 10 or > 1_000_000)
        {
            return (OperationResult.Fail("Starting points per captain must be between 10 and 1,000,000."), null);
        }

        if (input.BaseBid < 0 || input.BaseBid > input.StartingPoints)
        {
            return (OperationResult.Fail("Base bid must be between 0 and starting points."), null);
        }

        var title = string.IsNullOrWhiteSpace(input.Title)
            ? $"{tournament.Name} — Player Auction"
            : input.Title.Trim();

        if (title.Length > 150) title = title[..150];

        var now = IstTime.UtcNow;
        var auction = new Auction
        {
            TournamentId = tournament.TournamentId,
            Title = title,
            StartingPoints = input.StartingPoints,
            BaseBid = input.BaseBid,
            Status = AuctionStatus.NotStarted,
            CreatedBy = adminId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Auctions.Add(auction);
        await db.SaveChangesAsync(cancellationToken);

        // Automatically pull all registered tournament players into the bowl.
        var regQuery = db.Registrations
            .AsNoTracking()
            .Where(r => r.Link.TournamentId == tournament.TournamentId && !r.IsDeleted);

        regQuery = input.ApprovedOnly
            ? regQuery.Where(r => r.Status == RegistrationStatus.Approved)
            : regQuery.Where(r => r.Status != RegistrationStatus.Rejected);

        var regIds = await regQuery.Select(r => r.RegistrationId).ToListAsync(cancellationToken);
        foreach (var regId in regIds)
        {
            db.AuctionLots.Add(new AuctionLot
            {
                AuctionId = auction.AuctionId,
                RegistrationId = regId,
                Status = AuctionLotStatus.InBowl,
                RoundNumber = 1
            });
        }

        if (regIds.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        await audit.LogAsync(
            AuditActions.AuctionCreated,
            "Auction",
            auction.AuctionId.ToString(CultureInfo.InvariantCulture),
            new { tournament.TournamentId, playersInBowl = regIds.Count, input.StartingPoints },
            adminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), auction.AuctionId);
    }

    public async Task<AuctionSetupViewModel?> GetSetupAsync(int auctionId, CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions
            .AsNoTracking()
            .Include(a => a.Tournament)
            .FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);

        if (auction is null) return null;

        var teams = await LoadTeamSummariesAsync(auctionId, cancellationToken);
        var inBowl = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.InBowl, cancellationToken);
        var sold = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold, cancellationToken);
        var unsold = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Unsold, cancellationToken);

        var unadded = await db.Registrations
            .CountAsync(r =>
                r.Link.TournamentId == auction.TournamentId &&
                !r.IsDeleted &&
                r.Status != RegistrationStatus.Rejected &&
                !db.AuctionLots.Any(l => l.AuctionId == auctionId && l.RegistrationId == r.RegistrationId),
                cancellationToken);

        var assignedCaptainIds = teams
            .Where(t => t.CaptainRegistrationId.HasValue)
            .Select(t => t.CaptainRegistrationId!.Value)
            .ToHashSet();

        var soldLotRegIds = await db.AuctionLots
            .AsNoTracking()
            .Where(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold && l.SaleOrder != null)
            .Select(l => l.RegistrationId)
            .ToListAsync(cancellationToken);
        var soldSet = soldLotRegIds.ToHashSet();

        // Available captains from existing tournament players (Approved listed first, then Pending).
        var availableCaptains = await db.Registrations
            .AsNoTracking()
            .Where(r => r.Link.TournamentId == auction.TournamentId && !r.IsDeleted && r.Status != RegistrationStatus.Rejected)
            .OrderByDescending(r => r.Status == RegistrationStatus.Approved)
            .ThenBy(r => r.FullName)
            .Select(r => new AvailableCaptainOption(r.RegistrationId, r.RegNumber, r.FullName, r.PlayerRole, r.Taluka))
            .ToListAsync(cancellationToken);

        availableCaptains = availableCaptains
            .Where(c => !assignedCaptainIds.Contains(c.RegistrationId) && !soldSet.Contains(c.RegistrationId))
            .ToList();

        return new AuctionSetupViewModel(
            auction.AuctionId,
            auction.TournamentId,
            auction.Tournament.Name,
            auction.Tournament.EditionNumber,
            auction.Tournament.LogoPath is not null,
            auction.Title,
            auction.Status,
            auction.StartingPoints,
            auction.BaseBid,
            inBowl,
            sold,
            unsold,
            unadded,
            teams,
            availableCaptains);
    }

    public async Task<OperationResult> UpdateSettingsAsync(
        int auctionId,
        AuctionSettingsInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions
            .Include(a => a.Teams)
            .ThenInclude(t => t.SoldLots)
            .FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);

        if (auction is null) return OperationResult.Fail("Auction not found.");

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length is < 3 or > 150) return OperationResult.Fail("Title must be between 3 and 150 characters.");
        if (input.StartingPoints is < 10 or > 1_000_000) return OperationResult.Fail("Starting points must be between 10 and 1,000,000.");
        if (input.BaseBid < 0 || input.BaseBid > input.StartingPoints) return OperationResult.Fail("Base bid must be between 0 and starting points.");

        var anySales = await db.AuctionLots.AnyAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold && l.SaleOrder != null, cancellationToken);
        if (anySales && input.StartingPoints != auction.StartingPoints)
        {
            return OperationResult.Fail("Cannot change starting points after players have already been sold. Undo sales first if needed.");
        }

        auction.Title = title;
        auction.StartingPoints = input.StartingPoints;
        auction.BaseBid = input.BaseBid;
        auction.UpdatedAtUtc = IstTime.UtcNow;

        foreach (var team in auction.Teams)
        {
            if (!team.SoldLots.Any(l => l.SaleOrder != null))
            {
                team.StartingPoints = input.StartingPoints;
                team.RemainingPoints = input.StartingPoints;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionUpdated,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { auction.Title, auction.StartingPoints, auction.BaseBid },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<(OperationResult Result, int AddedCount)> SyncPlayersIntoBowlAsync(
        int auctionId,
        bool approvedOnly,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return (OperationResult.Fail("Auction not found."), 0);

        var regQuery = db.Registrations
            .AsNoTracking()
            .Where(r =>
                r.Link.TournamentId == auction.TournamentId &&
                !r.IsDeleted &&
                !db.AuctionLots.Any(l => l.AuctionId == auctionId && l.RegistrationId == r.RegistrationId));

        regQuery = approvedOnly
            ? regQuery.Where(r => r.Status == RegistrationStatus.Approved)
            : regQuery.Where(r => r.Status != RegistrationStatus.Rejected);

        var newIds = await regQuery.Select(r => r.RegistrationId).ToListAsync(cancellationToken);
        if (newIds.Count == 0) return (OperationResult.Ok(), 0);

        foreach (var regId in newIds)
        {
            db.AuctionLots.Add(new AuctionLot
            {
                AuctionId = auctionId,
                RegistrationId = regId,
                Status = AuctionLotStatus.InBowl,
                RoundNumber = 1
            });
        }

        auction.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionUpdated,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { action = "sync_players", added = newIds.Count },
            adminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), newIds.Count);
    }

    public async Task<OperationResult> SaveTeamAsync(
        int auctionId,
        AuctionTeamInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return OperationResult.Fail("Auction not found.");

        var teamName = (input.TeamName ?? string.Empty).Trim();
        var captainName = (input.CaptainName ?? string.Empty).Trim();
        var color = (input.ColorHex ?? "#15803d").Trim();
        if (teamName.Length is < 2 or > 100) return OperationResult.Fail("Team name must be between 2 and 100 characters.");
        if (!HexColorRegex().IsMatch(color)) color = "#15803d";

        Registration? captainReg = null;
        if (input.CaptainRegistrationId.HasValue)
        {
            captainReg = await db.Registrations
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.RegistrationId == input.CaptainRegistrationId.Value &&
                    r.Link.TournamentId == auction.TournamentId &&
                    !r.IsDeleted,
                    cancellationToken);

            if (captainReg is null)
            {
                return OperationResult.Fail("Selected captain player was not found in this tournament.");
            }

            var alreadyCaptain = await db.AuctionTeams.AnyAsync(t =>
                t.AuctionId == auctionId &&
                t.CaptainRegistrationId == captainReg.RegistrationId &&
                (!input.TeamId.HasValue || t.TeamId != input.TeamId.Value),
                cancellationToken);
            if (alreadyCaptain)
            {
                return OperationResult.Fail($"{captainReg.FullName} is already captain of another team.");
            }

            var alreadyBidSold = await db.AuctionLots.AnyAsync(l =>
                l.AuctionId == auctionId &&
                l.RegistrationId == captainReg.RegistrationId &&
                l.Status == AuctionLotStatus.Sold &&
                l.SaleOrder != null,
                cancellationToken);
            if (alreadyBidSold)
            {
                return OperationResult.Fail($"{captainReg.FullName} has already been sold to a team.");
            }

            captainName = captainReg.FullName;
        }
        else if (captainName.Length is < 2 or > 100)
        {
            return OperationResult.Fail("Select a captain from the player list or type an external captain name (2–100 chars).");
        }

        var dup = await db.AuctionTeams.AnyAsync(t =>
            t.AuctionId == auctionId &&
            t.TeamName == teamName &&
            (!input.TeamId.HasValue || t.TeamId != input.TeamId.Value),
            cancellationToken);
        if (dup) return OperationResult.Fail($"A team named '{teamName}' already exists in this auction.");

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            AuctionTeam team;
            if (input.TeamId.HasValue)
            {
                team = await db.AuctionTeams.FirstOrDefaultAsync(t => t.AuctionId == auctionId && t.TeamId == input.TeamId.Value, cancellationToken)
                    ?? throw new InvalidOperationException("Team not found.");

                // Release old captain lot back to bowl if captain changed.
                if (team.CaptainRegistrationId.HasValue && team.CaptainRegistrationId != captainReg?.RegistrationId)
                {
                    var oldLot = await db.AuctionLots.FirstOrDefaultAsync(l =>
                        l.AuctionId == auctionId && l.RegistrationId == team.CaptainRegistrationId.Value && l.SaleOrder == null,
                        cancellationToken);
                    if (oldLot is not null)
                    {
                        oldLot.Status = AuctionLotStatus.InBowl;
                        oldLot.SoldToTeamId = null;
                        oldLot.SoldPrice = null;
                        oldLot.SoldAtUtc = null;
                    }
                }

                team.TeamName = teamName;
                team.CaptainName = captainName;
                team.CaptainRegistrationId = captainReg?.RegistrationId;
                team.ColorHex = color;
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                team = new AuctionTeam
                {
                    AuctionId = auctionId,
                    TeamName = teamName,
                    CaptainName = captainName,
                    CaptainRegistrationId = captainReg?.RegistrationId,
                    ColorHex = color,
                    StartingPoints = auction.StartingPoints,
                    RemainingPoints = auction.StartingPoints,
                    CreatedAtUtc = IstTime.UtcNow
                };
                db.AuctionTeams.Add(team);
                await db.SaveChangesAsync(cancellationToken);
            }

            // Automatically assign captain player to this team & remove from the bowl (SaleOrder = NULL protects from Undo Last Sale).
            if (captainReg is not null)
            {
                var lot = await db.AuctionLots.FirstOrDefaultAsync(l =>
                    l.AuctionId == auctionId && l.RegistrationId == captainReg.RegistrationId,
                    cancellationToken);

                if (lot is null)
                {
                    lot = new AuctionLot
                    {
                        AuctionId = auctionId,
                        RegistrationId = captainReg.RegistrationId,
                        RoundNumber = 1
                    };
                    db.AuctionLots.Add(lot);
                }

                lot.Status = AuctionLotStatus.Sold;
                lot.SoldToTeamId = team.TeamId;
                lot.SoldPrice = 0;
                lot.SoldAtUtc = IstTime.UtcNow;
                lot.SaleOrder = null;

                if (auction.CurrentLotId == lot.LotId)
                {
                    auction.CurrentLotId = null;
                }
            }

            auction.UpdatedAtUtc = IstTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });

        await audit.LogAsync(
            AuditActions.AuctionTeamSaved,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { teamName, captainName, captainRegId = captainReg?.RegistrationId },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> DeleteTeamAsync(
        int auctionId,
        int teamId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var team = await db.AuctionTeams
            .Include(t => t.SoldLots)
            .FirstOrDefaultAsync(t => t.AuctionId == auctionId && t.TeamId == teamId, cancellationToken);

        if (team is null) return OperationResult.Fail("Team not found.");
        if (team.SoldLots.Any(l => l.SaleOrder != null))
        {
            return OperationResult.Fail("Cannot remove a team that already has auction-bought players. Undo their sales first.");
        }

        // Return assigned captain player back into the bowl cleanly.
        foreach (var capLot in team.SoldLots.Where(l => l.SaleOrder == null))
        {
            capLot.Status = AuctionLotStatus.InBowl;
            capLot.SoldToTeamId = null;
            capLot.SoldPrice = null;
            capLot.SoldAtUtc = null;
        }

        db.AuctionTeams.Remove(team);
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionTeamDeleted,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { team.TeamName },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> SetStatusAsync(
        int auctionId,
        AuctionStatus status,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return OperationResult.Fail("Auction not found.");

        if (status == AuctionStatus.Live)
        {
            var teamCount = await db.AuctionTeams.CountAsync(t => t.AuctionId == auctionId, cancellationToken);
            if (teamCount < 2)
            {
                return OperationResult.Fail("Add at least 2 teams/captains before starting the live auction.");
            }
        }

        auction.Status = status;
        auction.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionUpdated,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { status = status.ToDbValue() },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<AuctionLiveState?> GetLiveStateAsync(int auctionId, CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions
            .AsNoTracking()
            .Include(a => a.Tournament)
            .FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);

        if (auction is null) return null;

        var teams = await LoadTeamSummariesAsync(auctionId, cancellationToken);
        var inBowl = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.InBowl, cancellationToken);
        var sold = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold, cancellationToken);
        var unsold = await db.AuctionLots.CountAsync(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Unsold, cancellationToken);

        var currentRound = await db.AuctionLots
            .Where(l => l.AuctionId == auctionId)
            .Select(l => (int?)l.RoundNumber)
            .MaxAsync(cancellationToken) ?? 1;

        AuctionPlayerCard? currentCard = null;
        if (auction.CurrentLotId.HasValue)
        {
            currentCard = await LoadPlayerCardAsync(auction.CurrentLotId.Value, cancellationToken);
        }

        var lastSale = await db.AuctionLots
            .AsNoTracking()
            .Where(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold && l.SaleOrder != null)
            .OrderByDescending(l => l.SaleOrder)
            .Select(l => new AuctionLastSaleInfo(
                l.LotId,
                l.Registration.FullName,
                l.Registration.RegNumber,
                l.SoldToTeam!.TeamName,
                l.SoldToTeam.ColorHex,
                l.SoldPrice ?? 0))
            .FirstOrDefaultAsync(cancellationToken);

        return new AuctionLiveState(
            auction.AuctionId,
            auction.TournamentId,
            auction.Tournament.Name,
            auction.Tournament.LogoPath is not null,
            auction.Title,
            auction.Status,
            auction.StartingPoints,
            auction.BaseBid,
            inBowl,
            sold,
            unsold,
            currentRound,
            currentCard,
            lastSale,
            teams);
    }

    public async Task<AuctionActionResult> PickRandomChitAsync(
        int auctionId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return new AuctionActionResult(false, "Auction not found.");

        if (auction.CurrentLotId.HasValue)
        {
            var existingOpen = await db.AuctionLots
                .AnyAsync(l => l.LotId == auction.CurrentLotId.Value && l.Status == AuctionLotStatus.InBowl, cancellationToken);
            if (existingOpen)
            {
                return new AuctionActionResult(false, "Finish the current player (SOLD or UNSOLD) before picking the next chit.");
            }
        }

        var inBowlIds = await db.AuctionLots
            .AsNoTracking()
            .Where(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.InBowl)
            .Select(l => l.LotId)
            .ToListAsync(cancellationToken);

        if (inBowlIds.Count == 0)
        {
            return new AuctionActionResult(false, "The bowl is empty! Put unsold players back in or mark the auction complete.");
        }

        var pickedId = inBowlIds[RandomNumberGenerator.GetInt32(inBowlIds.Count)];
        auction.CurrentLotId = pickedId;
        if (auction.Status == AuctionStatus.NotStarted)
        {
            auction.Status = AuctionStatus.Live;
        }
        auction.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var card = await LoadPlayerCardAsync(pickedId, cancellationToken);
        var state = await GetLiveStateAsync(auctionId, cancellationToken);
        return new AuctionActionResult(true, State: state, PickedPlayer: card);
    }

    public async Task<AuctionActionResult> MarkSoldAsync(
        int auctionId,
        long lotId,
        int teamId,
        int price,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (price < 0) return new AuctionActionResult(false, "Bid amount cannot be negative.");

        var strategy = db.Database.CreateExecutionStrategy();
        var txOutcome = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
            if (auction is null) return new AuctionActionResult(false, "Auction not found.");

            var lot = await db.AuctionLots
                .Include(l => l.Registration)
                .FirstOrDefaultAsync(l => l.AuctionId == auctionId && l.LotId == lotId, cancellationToken);
            if (lot is null) return new AuctionActionResult(false, "Player lot not found.");
            if (lot.Status != AuctionLotStatus.InBowl) return new AuctionActionResult(false, "This player is no longer in the bowl.");

            var team = await db.AuctionTeams.FirstOrDefaultAsync(t => t.AuctionId == auctionId && t.TeamId == teamId, cancellationToken);
            if (team is null) return new AuctionActionResult(false, "Please select a winning team/captain.");

            if (team.RemainingPoints < price)
            {
                return new AuctionActionResult(
                    false,
                    $"{team.TeamName} only has {team.RemainingPoints} points left — cannot bid {price}.");
            }

            var maxOrder = await db.AuctionLots
                .Where(l => l.AuctionId == auctionId && l.SaleOrder != null)
                .Select(l => l.SaleOrder)
                .MaxAsync(cancellationToken) ?? 0;

            var now = IstTime.UtcNow;
            team.RemainingPoints -= price;
            lot.Status = AuctionLotStatus.Sold;
            lot.SoldToTeamId = team.TeamId;
            lot.SoldPrice = price;
            lot.SoldAtUtc = now;
            lot.SaleOrder = maxOrder + 1;

            if (auction.CurrentLotId == lot.LotId)
            {
                auction.CurrentLotId = null;
            }
            if (auction.Status == AuctionStatus.NotStarted)
            {
                auction.Status = AuctionStatus.Live;
            }
            auction.UpdatedAtUtc = now;

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new AuctionActionResult(
                true,
                SaleInfo: new AuctionLastSaleInfo(lot.LotId, lot.Registration.FullName, lot.Registration.RegNumber, team.TeamName, team.ColorHex, price));
        });

        if (!txOutcome.Succeeded) return txOutcome;

        await audit.LogAsync(
            AuditActions.AuctionLotSold,
            "AuctionLot",
            lotId.ToString(CultureInfo.InvariantCulture),
            new { auctionId, teamId, price },
            adminId,
            ipHash,
            cancellationToken);

        var state = await GetLiveStateAsync(auctionId, cancellationToken);
        return txOutcome with { State = state };
    }

    public async Task<AuctionActionResult> MarkUnsoldAsync(
        int auctionId,
        long lotId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return new AuctionActionResult(false, "Auction not found.");

        var lot = await db.AuctionLots.FirstOrDefaultAsync(l => l.AuctionId == auctionId && l.LotId == lotId, cancellationToken);
        if (lot is null) return new AuctionActionResult(false, "Player lot not found.");
        if (lot.Status != AuctionLotStatus.InBowl) return new AuctionActionResult(false, "This player is no longer in the bowl.");

        lot.Status = AuctionLotStatus.Unsold;
        lot.SoldToTeamId = null;
        lot.SoldPrice = null;
        lot.SoldAtUtc = null;
        if (auction.CurrentLotId == lot.LotId)
        {
            auction.CurrentLotId = null;
        }
        auction.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionLotUnsold,
            "AuctionLot",
            lotId.ToString(CultureInfo.InvariantCulture),
            new { auctionId },
            adminId,
            ipHash,
            cancellationToken);

        var state = await GetLiveStateAsync(auctionId, cancellationToken);
        return new AuctionActionResult(true, State: state);
    }

    public async Task<AuctionActionResult> UndoLastSaleAsync(
        int auctionId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var txOutcome = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
            if (auction is null) return new AuctionActionResult(false, "Auction not found.");

            var lastLot = await db.AuctionLots
                .Include(l => l.SoldToTeam)
                .Include(l => l.Registration)
                .Where(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Sold && l.SaleOrder != null)
                .OrderByDescending(l => l.SaleOrder)
                .FirstOrDefaultAsync(cancellationToken);

            if (lastLot is null)
            {
                return new AuctionActionResult(false, "There is no completed sale to undo.");
            }

            var refundedPrice = lastLot.SoldPrice ?? 0;
            var prevTeamName = lastLot.SoldToTeam?.TeamName ?? "";
            if (lastLot.SoldToTeam is not null)
            {
                lastLot.SoldToTeam.RemainingPoints += refundedPrice;
            }

            lastLot.Status = AuctionLotStatus.InBowl;
            lastLot.SoldToTeamId = null;
            lastLot.SoldPrice = null;
            lastLot.SoldAtUtc = null;
            lastLot.SaleOrder = null;

            auction.CurrentLotId = lastLot.LotId;
            auction.UpdatedAtUtc = IstTime.UtcNow;

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new AuctionActionResult(
                true,
                SaleInfo: new AuctionLastSaleInfo(lastLot.LotId, lastLot.Registration.FullName, lastLot.Registration.RegNumber, prevTeamName, "#64748b", refundedPrice));
        });

        if (!txOutcome.Succeeded) return txOutcome;

        await audit.LogAsync(
            AuditActions.AuctionSaleUndone,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { lotId = txOutcome.SaleInfo?.LotId, refunded = txOutcome.SaleInfo?.SoldPrice },
            adminId,
            ipHash,
            cancellationToken);

        var state = await GetLiveStateAsync(auctionId, cancellationToken);
        return txOutcome with { State = state };
    }

    public async Task<AuctionActionResult> PutUnsoldBackInBowlAsync(
        int auctionId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);
        if (auction is null) return new AuctionActionResult(false, "Auction not found.");

        var unsoldLots = await db.AuctionLots
            .Where(l => l.AuctionId == auctionId && l.Status == AuctionLotStatus.Unsold)
            .ToListAsync(cancellationToken);

        if (unsoldLots.Count == 0)
        {
            return new AuctionActionResult(false, "No unsold players to put back into the bowl.");
        }

        var nextRound = (await db.AuctionLots
            .Where(l => l.AuctionId == auctionId)
            .Select(l => (int?)l.RoundNumber)
            .MaxAsync(cancellationToken) ?? 1) + 1;

        foreach (var lot in unsoldLots)
        {
            lot.Status = AuctionLotStatus.InBowl;
            lot.RoundNumber = nextRound;
        }

        auction.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.AuctionUnsoldRequeued,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { count = unsoldLots.Count, round = nextRound },
            adminId,
            ipHash,
            cancellationToken);

        var state = await GetLiveStateAsync(auctionId, cancellationToken);
        return new AuctionActionResult(true, State: state, AffectedCount: unsoldLots.Count);
    }

    public async Task<AuctionResultsViewModel?> GetResultsAsync(
        int auctionId,
        string? search = null,
        string? role = null,
        CancellationToken cancellationToken = default)
    {
        var auction = await db.Auctions
            .AsNoTracking()
            .Include(a => a.Tournament)
            .FirstOrDefaultAsync(a => a.AuctionId == auctionId, cancellationToken);

        if (auction is null) return null;

        var todayIst = IstTime.TodayIst();
        var teams = await LoadTeamSummariesAsync(auctionId, cancellationToken);

        var allLots = await db.AuctionLots
            .AsNoTracking()
            .Include(l => l.Registration)
            .Include(l => l.SoldToTeam)
            .Where(l => l.AuctionId == auctionId)
            .OrderBy(l => l.SaleOrder)
            .ThenBy(l => l.Registration.RegNumber)
            .ToListAsync(cancellationToken);

        AuctionSoldRow MapRow(AuctionLot l) => new(
            l.LotId,
            l.RegistrationId,
            l.Registration.RegNumber,
            l.Registration.FullName,
            l.Registration.PlayerRole,
            l.Registration.Taluka,
            AgeCalculator.CalculateCompletedYears(l.Registration.DateOfBirth, todayIst),
            l.SoldToTeamId,
            l.SoldToTeam?.TeamName,
            l.SoldToTeam?.ColorHex,
            l.SoldPrice,
            l.SoldAtUtc,
            l.RoundNumber,
            l.Status,
            l.SoldToTeam != null && l.SoldToTeam.CaptainRegistrationId == l.RegistrationId);

        var allSold = allLots
            .Where(l => l.Status == AuctionLotStatus.Sold)
            .Select(MapRow)
            .OrderByDescending(r => r.IsCaptain)
            .ThenBy(r => r.SoldAtUtc)
            .ToList();
        var allUnsold = allLots.Where(l => l.Status == AuctionLotStatus.Unsold).Select(MapRow).ToList();
        var inBowlCount = allLots.Count(l => l.Status == AuctionLotStatus.InBowl);
        var totalSpent = allSold.Sum(r => r.SoldPrice ?? 0);

        var squads = teams
            .Select(t => new AuctionSquadViewModel(
                t,
                allSold.Where(p => p.TeamId == t.TeamId).ToList()))
            .ToList();

        IEnumerable<AuctionSoldRow> filteredSold = allSold;
        IEnumerable<AuctionSoldRow> filteredUnsold = allUnsold;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filteredSold = filteredSold.Where(p =>
                p.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.City.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (p.TeamName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            filteredUnsold = filteredUnsold.Where(p =>
                p.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.City.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            filteredSold = filteredSold.Where(p => string.Equals(p.PlayerRole, role, StringComparison.OrdinalIgnoreCase));
            filteredUnsold = filteredUnsold.Where(p => string.Equals(p.PlayerRole, role, StringComparison.OrdinalIgnoreCase));
        }

        return new AuctionResultsViewModel(
            auction.AuctionId,
            auction.TournamentId,
            auction.Tournament.Name,
            auction.Title,
            auction.Status,
            auction.StartingPoints,
            inBowlCount,
            allSold.Count,
            allUnsold.Count,
            totalSpent,
            squads,
            filteredSold.ToList(),
            filteredUnsold.ToList());
    }

    public async Task<ExportFileResult> ExportResultsExcelAsync(
        int auctionId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var results = await GetResultsAsync(auctionId, null, null, cancellationToken);
        if (results is null)
        {
            return new ExportFileResult(false, null, null, null, "Auction not found.");
        }

        using var wb = new XLWorkbook();

        // Sheet 1: Team Squads
        var wsTeams = wb.Worksheets.Add("Team Squads");
        string[] tHeaders = ["Team", "Captain", "REG No", "Player Name", "Role", "City", "Sold Price (Pts)"];
        for (var c = 0; c < tHeaders.Length; c++) wsTeams.Cell(1, c + 1).Value = tHeaders[c];
        wsTeams.Range(1, 1, 1, tHeaders.Length).Style.Font.Bold = true;
        wsTeams.Range(1, 1, 1, tHeaders.Length).Style.Font.FontColor = XLColor.White;
        wsTeams.Range(1, 1, 1, tHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#0f4d31");

        var rIdx = 2;
        foreach (var sq in results.Squads)
        {
            if (sq.Players.Count == 0)
            {
                wsTeams.Cell(rIdx, 1).Value = ExcelSanitizer.Sanitize(sq.Team.TeamName);
                wsTeams.Cell(rIdx, 2).Value = ExcelSanitizer.Sanitize(sq.Team.CaptainName);
                wsTeams.Cell(rIdx, 4).Value = "(No players bought yet)";
                rIdx++;
                continue;
            }
            foreach (var p in sq.Players)
            {
                wsTeams.Cell(rIdx, 1).Value = ExcelSanitizer.Sanitize(sq.Team.TeamName);
                wsTeams.Cell(rIdx, 2).Value = ExcelSanitizer.Sanitize(sq.Team.CaptainName);
                wsTeams.Cell(rIdx, 3).Value = $"REG-{p.RegNumber:D4}";
                wsTeams.Cell(rIdx, 4).Value = ExcelSanitizer.Sanitize(p.FullName);
                wsTeams.Cell(rIdx, 5).Value = ExcelSanitizer.Sanitize(p.PlayerRole);
                wsTeams.Cell(rIdx, 6).Value = ExcelSanitizer.Sanitize(p.City);
                wsTeams.Cell(rIdx, 7).Value = p.IsCaptain ? "CAPTAIN" : (p.SoldPrice ?? 0);
                rIdx++;
            }
        }
        wsTeams.SheetView.FreezeRows(1);
        wsTeams.Columns().AdjustToContents();

        // Sheet 2: Purse Summary
        var wsSum = wb.Worksheets.Add("Purse Summary");
        string[] sHeaders = ["Team", "Captain", "Players Bought", "Starting Points", "Spent", "Remaining"];
        for (var c = 0; c < sHeaders.Length; c++) wsSum.Cell(1, c + 1).Value = sHeaders[c];
        wsSum.Range(1, 1, 1, sHeaders.Length).Style.Font.Bold = true;
        wsSum.Range(1, 1, 1, sHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#dcfce7");
        for (var i = 0; i < results.Squads.Count; i++)
        {
            var t = results.Squads[i].Team;
            wsSum.Cell(i + 2, 1).Value = ExcelSanitizer.Sanitize(t.TeamName);
            wsSum.Cell(i + 2, 2).Value = ExcelSanitizer.Sanitize(t.CaptainName);
            wsSum.Cell(i + 2, 3).Value = t.PlayersBought;
            wsSum.Cell(i + 2, 4).Value = t.StartingPoints;
            wsSum.Cell(i + 2, 5).Value = t.PointsSpent;
            wsSum.Cell(i + 2, 6).Value = t.RemainingPoints;
        }
        wsSum.Columns().AdjustToContents();

        // Sheet 3: Unsold Players
        var wsUnsold = wb.Worksheets.Add("Unsold Players");
        string[] uHeaders = ["REG No", "Player Name", "Role", "City", "Round"];
        for (var c = 0; c < uHeaders.Length; c++) wsUnsold.Cell(1, c + 1).Value = uHeaders[c];
        wsUnsold.Range(1, 1, 1, uHeaders.Length).Style.Font.Bold = true;
        wsUnsold.Range(1, 1, 1, uHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#fef3c7");
        for (var i = 0; i < results.UnsoldPlayers.Count; i++)
        {
            var p = results.UnsoldPlayers[i];
            wsUnsold.Cell(i + 2, 1).Value = $"REG-{p.RegNumber:D4}";
            wsUnsold.Cell(i + 2, 2).Value = ExcelSanitizer.Sanitize(p.FullName);
            wsUnsold.Cell(i + 2, 3).Value = ExcelSanitizer.Sanitize(p.PlayerRole);
            wsUnsold.Cell(i + 2, 4).Value = ExcelSanitizer.Sanitize(p.City);
            wsUnsold.Cell(i + 2, 5).Value = p.RoundNumber;
        }
        wsUnsold.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);

        await audit.LogAsync(
            AuditActions.ExportExcel,
            "Auction",
            auctionId.ToString(CultureInfo.InvariantCulture),
            new { sold = results.SoldCount, unsold = results.UnsoldCount },
            adminId,
            ipHash,
            cancellationToken);

        var safeName = ExcelSanitizer.SafeFileNamePart(results.TournamentName);
        var datePart = IstTime.ToIst(IstTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new ExportFileResult(
            true,
            ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"AuctionResults_{safeName}_{datePart}.xlsx");
    }

    private async Task<List<AuctionTeamSummary>> LoadTeamSummariesAsync(int auctionId, CancellationToken cancellationToken)
    {
        return await db.AuctionTeams
            .AsNoTracking()
            .Where(t => t.AuctionId == auctionId)
            .OrderBy(t => t.TeamId)
            .Select(t => new AuctionTeamSummary(
                t.TeamId,
                t.TeamName,
                t.CaptainName,
                t.ColorHex,
                t.StartingPoints,
                t.RemainingPoints,
                t.SoldLots.Count(l => l.Status == AuctionLotStatus.Sold),
                t.StartingPoints - t.RemainingPoints,
                t.CaptainRegistrationId))
            .ToListAsync(cancellationToken);
    }

    private async Task<AuctionPlayerCard?> LoadPlayerCardAsync(long lotId, CancellationToken cancellationToken)
    {
        var row = await db.AuctionLots
            .AsNoTracking()
            .Include(l => l.Registration)
            .Where(l => l.LotId == lotId)
            .Select(l => new
            {
                l.LotId,
                l.RegistrationId,
                l.Registration.RegNumber,
                l.Registration.FullName,
                l.Registration.PlayerRole,
                l.Registration.Taluka,
                l.Registration.DateOfBirth,
                l.Registration.AgeCategory,
                l.Registration.TshirtName,
                l.Registration.TshirtNumber,
                l.Registration.Achievements,
                l.Registration.PlayedBefore,
                l.RoundNumber
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null) return null;

        var age = AgeCalculator.CalculateCompletedYears(row.DateOfBirth, IstTime.TodayIst());
        return new AuctionPlayerCard(
            row.LotId,
            row.RegistrationId,
            row.RegNumber,
            row.FullName,
            row.PlayerRole,
            row.Taluka,
            age,
            row.AgeCategory,
            row.TshirtName,
            row.TshirtNumber,
            row.Achievements,
            row.PlayedBefore,
            row.RoundNumber,
            $"/Admin/Registrations/Photo/{row.RegistrationId}");
    }

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();
}

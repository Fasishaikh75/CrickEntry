using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RegLink.Application.Models;
using RegLink.Domain.Enums;
using RegLink.Infrastructure.Persistence;
using RegLink.Infrastructure.Security;
using RegLink.Infrastructure.Services;

namespace RegLink.UnitTests;

public sealed class AuctionServiceTests
{
    [Fact]
    public async Task FullAuctionLifecycle_PickBidSoldInsufficientUndoUnsoldRequeueExcel()
    {
        var options = new DbContextOptionsBuilder<RegLinkDbContext>()
            .UseSqlServer("Server=.\\SQLEXPRESS;Database=RegLinkDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        await using var db = new RegLinkDbContext(options);
        var tournamentId = await db.RegistrationLinks
            .AsNoTracking()
            .Where(l => l.Slug == "DEMO1PL202")
            .Select(l => l.TournamentId)
            .FirstOrDefaultAsync();
        var adminId = await db.AdminUsers.AsNoTracking().Select(a => a.AdminId).FirstOrDefaultAsync();

        if (tournamentId == 0 || adminId == 0)
        {
            return; // Skip if local sample DB isn't present.
        }

        // Clean any pre-existing auction for DEMO1PL202 safely before test.
        var existingId = await db.Auctions.Where(a => a.TournamentId == tournamentId).Select(a => (int?)a.AuctionId).FirstOrDefaultAsync();
        if (existingId.HasValue)
        {
            await CleanupAuctionAsync(db, existingId.Value);
        }

        var audit = new AuditService(db, NullLogger<AuditService>.Instance);
        var service = new AuctionService(db, audit);
        int? createdAuctionId = null;

        try
        {
            var (createRes, auctionId) = await service.CreateOrOpenForTournamentAsync(
                new CreateAuctionInput { TournamentId = tournamentId, StartingPoints = 1000, BaseBid = 10 },
                adminId,
                "test-hash");
            Assert.True(createRes.Succeeded, createRes.ErrorMessage);
            Assert.NotNull(auctionId);
            createdAuctionId = auctionId;

            Assert.True((await service.SaveTeamAsync(auctionId.Value, new AuctionTeamInput { TeamName = "Royal XI", CaptainName = "Rohit", ColorHex = "#2563eb" }, adminId, "test-hash")).Succeeded);
            Assert.True((await service.SaveTeamAsync(auctionId.Value, new AuctionTeamInput { TeamName = "Green Strikers", CaptainName = "Sachin", ColorHex = "#16a34a" }, adminId, "test-hash")).Succeeded);

            // Pick a real registered player as Captain for a 3rd team -> auto-removed from bowl, purse stays 1000!
            var setupBefore = await service.GetSetupAsync(auctionId.Value);
            Assert.NotNull(setupBefore);
            var capCandidate = setupBefore.AvailableCaptains.First();
            var initialBowl = setupBefore.InBowlCount;

            Assert.True((await service.SaveTeamAsync(auctionId.Value, new AuctionTeamInput { TeamName = "Gold Kings", CaptainRegistrationId = capCandidate.RegistrationId, ColorHex = "#d97706" }, adminId, "test-hash")).Succeeded);
            var setupAfterCap = await service.GetSetupAsync(auctionId.Value);
            Assert.Equal(initialBowl - 1, setupAfterCap!.InBowlCount);

            // Blocking same player as captain of another team
            var dupCap = await service.SaveTeamAsync(auctionId.Value, new AuctionTeamInput { TeamName = "Blue Lions", CaptainRegistrationId = capCandidate.RegistrationId, ColorHex = "#0ea5e9" }, adminId, "test-hash");
            Assert.False(dupCap.Succeeded);

            // Deleting the team returns captain back to the bowl
            var goldTeamId = setupAfterCap.Teams.First(t => t.TeamName == "Gold Kings").TeamId;
            Assert.True((await service.DeleteTeamAsync(auctionId.Value, goldTeamId, adminId, "test-hash")).Succeeded);
            var setupAfterDel = await service.GetSetupAsync(auctionId.Value);
            Assert.Equal(initialBowl, setupAfterDel!.InBowlCount);

            var live = await service.GetLiveStateAsync(auctionId.Value);
            Assert.NotNull(live);
            Assert.Equal(2, live.Teams.Count);
            Assert.True(live.InBowlCount >= 1);
            var teamA = live.Teams[0];

            // Pick a chit
            var pick = await service.PickRandomChitAsync(auctionId.Value, adminId, "test-hash");
            Assert.True(pick.Succeeded, pick.ErrorMessage);
            Assert.NotNull(pick.PickedPlayer);
            var lotId = pick.PickedPlayer.LotId;

            // Overspending blocked cleanly
            var overBid = await service.MarkSoldAsync(auctionId.Value, lotId, teamA.TeamId, 1500, adminId, "test-hash");
            Assert.False(overBid.Succeeded);

            // Valid sale: 1000 -> 800
            var sold = await service.MarkSoldAsync(auctionId.Value, lotId, teamA.TeamId, 200, adminId, "test-hash");
            Assert.True(sold.Succeeded, sold.ErrorMessage);
            Assert.Equal(800, sold.State!.Teams.First(t => t.TeamId == teamA.TeamId).RemainingPoints);
            Assert.Equal(1, sold.State.SoldCount);

            // Undo Last Sale: 800 -> 1000 & player returns to CurrentLot
            var undo = await service.UndoLastSaleAsync(auctionId.Value, adminId, "test-hash");
            Assert.True(undo.Succeeded, undo.ErrorMessage);
            Assert.Equal(1000, undo.State!.Teams.First(t => t.TeamId == teamA.TeamId).RemainingPoints);
            Assert.Equal(0, undo.State.SoldCount);
            Assert.Equal(lotId, undo.State.CurrentLot!.LotId);

            // Mark Unsold -> Requeue to Round 2
            var unsold = await service.MarkUnsoldAsync(auctionId.Value, lotId, adminId, "test-hash");
            Assert.True(unsold.Succeeded, unsold.ErrorMessage);
            Assert.Equal(1, unsold.State!.UnsoldCount);

            var requeue = await service.PutUnsoldBackInBowlAsync(auctionId.Value, adminId, "test-hash");
            Assert.True(requeue.Succeeded, requeue.ErrorMessage);
            Assert.Equal(2, requeue.State!.CurrentRound);
            Assert.Equal(0, requeue.State.UnsoldCount);

            // Export Results Excel
            var excel = await service.ExportResultsExcelAsync(auctionId.Value, adminId, "test-hash");
            Assert.True(excel.Succeeded, excel.ErrorMessage);
            Assert.NotNull(excel.Content);
            Assert.Equal((byte)'P', excel.Content[0]);
            Assert.Equal((byte)'K', excel.Content[1]);
        }
        finally
        {
            if (createdAuctionId.HasValue)
            {
                await CleanupAuctionAsync(db, createdAuctionId.Value);
            }
        }
    }

    private static async Task CleanupAuctionAsync(RegLinkDbContext db, int auctionId)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.AuctionId == auctionId);
        if (auction is not null)
        {
            auction.CurrentLotId = null;
            await db.SaveChangesAsync();
        }
        db.AuctionLots.RemoveRange(db.AuctionLots.Where(l => l.AuctionId == auctionId));
        db.AuctionTeams.RemoveRange(db.AuctionTeams.Where(t => t.AuctionId == auctionId));
        if (auction is not null) db.Auctions.Remove(auction);
        await db.SaveChangesAsync();
    }
}

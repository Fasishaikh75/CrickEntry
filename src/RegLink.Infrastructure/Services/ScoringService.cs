using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class ScoringService(
    RegLinkDbContext db,
    IAuditService audit) : IScoringService
{
    public async Task<IReadOnlyList<MatchListItem>> GetAllMatchesAsync(int? tournamentId = null, CancellationToken cancellationToken = default)
    {
        var query = db.Matches
            .AsNoTracking()
            .Include(m => m.Tournament)
            .Include(m => m.TeamA)
            .Include(m => m.TeamB)
            .Include(m => m.Innings)
            .AsQueryable();

        if (tournamentId.HasValue)
        {
            query = query.Where(m => m.TournamentId == tournamentId.Value);
        }

        var matches = await query
            .OrderByDescending(m => m.Status == MatchStatus.Live)
            .ThenBy(m => m.Status == MatchStatus.Completed)
            .ThenBy(m => m.ScheduledAtUtc ?? m.CreatedAtUtc)
            .ThenBy(m => m.MatchId)
            .ToListAsync(cancellationToken);

        return matches.Select(m =>
        {
            var i1 = m.Innings.FirstOrDefault(i => i.InningsNo == 1);
            var i2 = m.Innings.FirstOrDefault(i => i.InningsNo == 2);
            return new MatchListItem(
                m.MatchId,
                m.TournamentId,
                m.Tournament.Name,
                m.Title,
                m.PublicCode,
                m.TeamA.TeamName,
                m.TeamA.ColorHex,
                m.TeamB.TeamName,
                m.TeamB.ColorHex,
                m.OversPerInnings,
                m.Venue,
                m.Status,
                i1 is null ? null : $"{i1.Runs}/{i1.Wickets} ({CricketScoringCalculator.FormatOvers(i1.LegalBalls)})",
                i2 is null ? null : $"{i2.Runs}/{i2.Wickets} ({CricketScoringCalculator.FormatOvers(i2.LegalBalls)})",
                m.ResultText,
                m.ScheduledAtUtc.HasValue ? IstTime.FormatIst(m.ScheduledAtUtc.Value) : null);
        }).ToList();
    }

    public async Task<IReadOnlyList<ScoringTeamPickerItem>> GetAvailableTeamsAsync(CancellationToken cancellationToken = default)
    {
        return await db.AuctionTeams
            .AsNoTracking()
            .OrderBy(t => t.Auction.TournamentId)
            .ThenBy(t => t.TeamName)
            .Select(t => new ScoringTeamPickerItem(
                t.TeamId,
                t.Auction.TournamentId,
                t.TeamName,
                t.ColorHex,
                t.SoldLots.Count(l => l.Status == AuctionLotStatus.Sold)))
            .ToListAsync(cancellationToken);
    }

    public async Task<(OperationResult Result, int? MatchId)> CreateMatchAsync(
        CreateMatchInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (input.TeamAId <= 0 || input.TeamBId <= 0)
            return (OperationResult.Fail("Please select both teams."), null);
        if (input.TeamAId == input.TeamBId)
            return (OperationResult.Fail("Team A and Team B must be different teams."), null);
        if (input.OversPerInnings is < 1 or > 50)
            return (OperationResult.Fail("Overs per innings must be between 1 and 50."), null);

        var teamA = await db.AuctionTeams.Include(t => t.Auction).ThenInclude(a => a.Tournament)
            .FirstOrDefaultAsync(t => t.TeamId == input.TeamAId, cancellationToken);
        var teamB = await db.AuctionTeams.Include(t => t.Auction)
            .FirstOrDefaultAsync(t => t.TeamId == input.TeamBId, cancellationToken);

        if (teamA is null || teamB is null)
            return (OperationResult.Fail("One or both selected teams were not found."), null);
        if (teamA.Auction.TournamentId != teamB.Auction.TournamentId)
            return (OperationResult.Fail("Both teams must belong to the same tournament."), null);

        var tournament = teamA.Auction.Tournament;
        var title = string.IsNullOrWhiteSpace(input.Title)
            ? $"{teamA.TeamName} vs {teamB.TeamName}"
            : input.Title.Trim();
        if (title.Length > 150) title = title[..150];

        var venue = string.IsNullOrWhiteSpace(input.Venue) ? tournament.Venue : input.Venue.Trim();
        if (venue.Length > 160) venue = venue[..160];

        string code;
        do
        {
            code = SlugGenerator.Generate(8).ToUpperInvariant();
        }
        while (await db.Matches.AnyAsync(m => m.PublicCode == code, cancellationToken));

        var now = IstTime.UtcNow;
        var match = new CricketMatch
        {
            TournamentId = tournament.TournamentId,
            Title = title,
            PublicCode = code,
            TeamAId = teamA.TeamId,
            TeamBId = teamB.TeamId,
            OversPerInnings = input.OversPerInnings,
            Venue = venue,
            ScheduledAtUtc = input.ScheduledAtIst.HasValue ? IstTime.FromIstToUtc(input.ScheduledAtIst.Value) : null,
            Status = MatchStatus.Scheduled,
            CurrentInningsNo = 1,
            CreatedBy = adminId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Matches.Add(match);
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.MatchCreated,
            "Match",
            match.MatchId.ToString(CultureInfo.InvariantCulture),
            new { match.TournamentId, teamA = teamA.TeamName, teamB = teamB.TeamName, match.OversPerInnings },
            adminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), match.MatchId);
    }

    public async Task<(OperationResult Result, int CreatedCount, int SkippedCount)> GenerateFixturesAsync(
        GenerateFixturesInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (input.OversPerInnings is < 1 or > 50)
            return (OperationResult.Fail("Overs per innings must be between 1 and 50."), 0, 0);

        var tournament = await db.Tournaments
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TournamentId == input.TournamentId, cancellationToken);
        if (tournament is null)
            return (OperationResult.Fail("Please select a valid tournament."), 0, 0);

        List<int> teamIds;
        if (input.Format is FixtureFormat.SemiFinalsTop4 or FixtureFormat.FinalTop2)
        {
            var standings = await GetStandingsAsync(input.TournamentId, cancellationToken);
            teamIds = standings?.PointsTable.Select(r => r.TeamId).ToList() ?? [];
            if (input.Format == FixtureFormat.SemiFinalsTop4 && teamIds.Count < 4)
                return (OperationResult.Fail("Need at least 4 teams in this tournament to generate Semi-Finals."), 0, 0);
        }
        else
        {
            teamIds = await db.AuctionTeams
                .AsNoTracking()
                .Where(t => t.Auction.TournamentId == input.TournamentId)
                .OrderBy(t => t.TeamId)
                .Select(t => t.TeamId)
                .ToListAsync(cancellationToken);
        }

        if (teamIds.Count < 2)
            return (OperationResult.Fail("Add at least 2 teams in Live Auction before generating fixtures."), 0, 0);

        var fixtures = TournamentFixtureGenerator.Generate(teamIds, input.Format, input.ShuffleTeams);
        if (fixtures.Count == 0)
            return (OperationResult.Fail("No fixtures could be generated for the selected format."), 0, 0);

        // Avoid duplicate unplayed/played fixtures for the same pair in Round-Robin / Two Groups.
        var existingPairs = new HashSet<(int, int)>();
        var checkDuplicates = input.Format is FixtureFormat.RoundRobin or FixtureFormat.TwoGroups;
        if (checkDuplicates)
        {
            var existing = await db.Matches
                .AsNoTracking()
                .Where(m => m.TournamentId == input.TournamentId)
                .Select(m => new { m.TeamAId, m.TeamBId })
                .ToListAsync(cancellationToken);
            foreach (var e in existing)
            {
                existingPairs.Add(e.TeamAId < e.TeamBId ? (e.TeamAId, e.TeamBId) : (e.TeamBId, e.TeamAId));
            }
        }

        var usedCodes = (await db.Matches.AsNoTracking().Select(m => m.PublicCode).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var venue = string.IsNullOrWhiteSpace(input.Venue) ? tournament.Venue : input.Venue.Trim();
        if (venue.Length > 160) venue = venue[..160];
        var slotMinutes = Math.Clamp(input.SlotMinutes, 15, 480);
        var now = IstTime.UtcNow;

        var created = 0;
        var skipped = 0;
        foreach (var f in fixtures)
        {
            var pairKey = f.TeamAId < f.TeamBId ? (f.TeamAId, f.TeamBId) : (f.TeamBId, f.TeamAId);
            if (checkDuplicates && existingPairs.Contains(pairKey))
            {
                skipped++;
                continue;
            }

            string code;
            do
            {
                code = SlugGenerator.Generate(8).ToUpperInvariant();
            }
            while (!usedCodes.Add(code));

            DateTime? scheduledUtc = null;
            if (input.FirstMatchStartIst.HasValue)
            {
                scheduledUtc = IstTime.FromIstToUtc(input.FirstMatchStartIst.Value.AddMinutes(f.SlotIndex * slotMinutes));
            }

            db.Matches.Add(new CricketMatch
            {
                TournamentId = tournament.TournamentId,
                Title = f.Title.Length > 150 ? f.Title[..150] : f.Title,
                PublicCode = code,
                TeamAId = f.TeamAId,
                TeamBId = f.TeamBId,
                OversPerInnings = input.OversPerInnings,
                Venue = venue,
                ScheduledAtUtc = scheduledUtc,
                Status = MatchStatus.Scheduled,
                CurrentInningsNo = 1,
                CreatedBy = adminId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });

            if (checkDuplicates) existingPairs.Add(pairKey);
            created++;
        }

        if (created > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await audit.LogAsync(
                AuditActions.FixturesGenerated,
                "Tournament",
                tournament.TournamentId.ToString(CultureInfo.InvariantCulture),
                new { format = input.Format.ToString(), created, skipped, input.OversPerInnings },
                adminId,
                ipHash,
                cancellationToken);
        }

        return (OperationResult.Ok(), created, skipped);
    }

    public async Task<OperationResult> DeleteScheduledMatchAsync(
        int matchId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var match = await db.Matches
            .Include(m => m.Innings)
            .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);

        if (match is null) return OperationResult.Fail("Match not found.");
        if (match.Status != MatchStatus.Scheduled || match.Innings.Count > 0)
            return OperationResult.Fail("Only unplayed scheduled matches can be deleted.");

        var title = match.Title;
        var tournamentId = match.TournamentId;
        db.Matches.Remove(match);
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.MatchDeleted,
            "Match",
            matchId.ToString(CultureInfo.InvariantCulture),
            new { tournamentId, title },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<ScoringActionResult> StartMatchAsync(
        int matchId,
        StartMatchInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var match = await db.Matches
            .Include(m => m.Innings)
            .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);

        if (match is null) return new ScoringActionResult(false, "Match not found.");
        if (match.Status != MatchStatus.Scheduled) return new ScoringActionResult(false, "Match has already started.");
        if (input.TossWinnerTeamId != match.TeamAId && input.TossWinnerTeamId != match.TeamBId)
            return new ScoringActionResult(false, "Please select the toss-winning team.");

        var otherTeamId = input.TossWinnerTeamId == match.TeamAId ? match.TeamBId : match.TeamAId;
        var battingFirstId = input.TossDecision == TossDecision.Bat ? input.TossWinnerTeamId : otherTeamId;
        var bowlingFirstId = battingFirstId == match.TeamAId ? match.TeamBId : match.TeamAId;

        var batSquadCount = await GetSquadCountAsync(battingFirstId, cancellationToken);
        var maxWickets = Math.Clamp(batSquadCount - 1, 1, 10);
        if (batSquadCount < 2) maxWickets = 10; // allow fallback scoring for small test squads

        match.TossWinnerTeamId = input.TossWinnerTeamId;
        match.TossDecision = input.TossDecision;
        match.Status = MatchStatus.Live;
        match.CurrentInningsNo = 1;
        match.UpdatedAtUtc = IstTime.UtcNow;

        db.MatchInnings.Add(new MatchInnings
        {
            MatchId = match.MatchId,
            InningsNo = 1,
            BattingTeamId = battingFirstId,
            BowlingTeamId = bowlingFirstId,
            MaxWickets = maxWickets
        });

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.MatchStarted,
            "Match",
            match.MatchId.ToString(CultureInfo.InvariantCulture),
            new { input.TossWinnerTeamId, decision = input.TossDecision.ToDbValue() },
            adminId,
            ipHash,
            cancellationToken);

        return new ScoringActionResult(true, State: await GetLiveStateByIdAsync(matchId, cancellationToken));
    }

    public async Task<ScoringActionResult> SetCreasePlayersAsync(
        int matchId,
        SetCreaseInput input,
        CancellationToken cancellationToken = default)
    {
        var match = await db.Matches
            .Include(m => m.Innings)
            .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);
        if (match is null) return new ScoringActionResult(false, "Match not found.");
        if (match.Status != MatchStatus.Live) return new ScoringActionResult(false, "Match is not live.");

        var innings = match.Innings.FirstOrDefault(i => i.InningsNo == match.CurrentInningsNo);
        if (innings is null) return new ScoringActionResult(false, "Active innings not found.");

        if (input.StrikerRegId.HasValue) innings.StrikerRegId = input.StrikerRegId.Value;
        if (input.NonStrikerRegId.HasValue) innings.NonStrikerRegId = input.NonStrikerRegId.Value;
        if (input.BowlerRegId.HasValue) innings.BowlerRegId = input.BowlerRegId.Value;

        if (innings.StrikerRegId.HasValue && innings.NonStrikerRegId.HasValue && innings.StrikerRegId == innings.NonStrikerRegId)
            return new ScoringActionResult(false, "Striker and non-striker must be different players.");

        match.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return new ScoringActionResult(true, State: await GetLiveStateByIdAsync(matchId, cancellationToken));
    }

    public async Task<ScoringActionResult> RecordBallAsync(
        int matchId,
        RecordBallInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (input.RunsOffBat is < 0 or > 12) return new ScoringActionResult(false, "Invalid runs off bat.");
        if (input.ExtraRuns is < 0 or > 12) return new ScoringActionResult(false, "Invalid extra runs.");

        var strategy = db.Database.CreateExecutionStrategy();
        string? eventBanner = null;
        var completedNow = false;
        string? resultText = null;

        var outcome = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var match = await db.Matches
                .Include(m => m.TeamA)
                .Include(m => m.TeamB)
                .Include(m => m.Innings)
                .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);

            if (match is null) return new ScoringActionResult(false, "Match not found.");
            if (match.Status != MatchStatus.Live) return new ScoringActionResult(false, "Match is not currently live.");

            var innings = match.Innings.FirstOrDefault(i => i.InningsNo == match.CurrentInningsNo);
            if (innings is null || innings.IsCompleted) return new ScoringActionResult(false, "Current innings is already completed.");

            if (!innings.StrikerRegId.HasValue || !innings.NonStrikerRegId.HasValue || !innings.BowlerRegId.HasValue)
                return new ScoringActionResult(false, "Please select striker, non-striker, and bowler first.");

            if (input.IsWicket && input.WicketType == WicketType.None)
                return new ScoringActionResult(false, "Please choose the wicket type.");

            var extraRuns = input.ExtraType switch
            {
                ExtraType.Wide or ExtraType.NoBall => Math.Max(1, input.ExtraRuns),
                ExtraType.Bye or ExtraType.LegBye => Math.Max(1, input.ExtraRuns),
                _ => 0
            };

            var runsOffBat = input.ExtraType is ExtraType.Wide or ExtraType.Bye or ExtraType.LegBye
                ? 0
                : input.RunsOffBat;

            var isLegal = input.ExtraType.IsLegalDelivery();
            var existingCount = await db.BallEvents.CountAsync(b => b.InningsId == innings.InningsId, cancellationToken);
            var overNo = innings.LegalBalls / 6;
            var ballInOver = isLegal ? (innings.LegalBalls % 6) + 1 : innings.LegalBalls % 6;

            long? dismissedRegId = null;
            if (input.IsWicket)
            {
                dismissedRegId = input.DismissedRegId is > 0 &&
                                 (input.DismissedRegId == innings.StrikerRegId || input.DismissedRegId == innings.NonStrikerRegId)
                    ? input.DismissedRegId
                    : innings.StrikerRegId;
            }

            var ball = new BallEvent
            {
                InningsId = innings.InningsId,
                SequenceNo = existingCount + 1,
                OverNo = overNo,
                BallInOver = ballInOver,
                StrikerRegId = innings.StrikerRegId.Value,
                NonStrikerRegId = innings.NonStrikerRegId.Value,
                BowlerRegId = innings.BowlerRegId.Value,
                RunsOffBat = runsOffBat,
                ExtraType = input.ExtraType,
                ExtraRuns = extraRuns,
                IsLegalBall = isLegal,
                IsWicket = input.IsWicket,
                WicketType = input.IsWicket ? input.WicketType : WicketType.None,
                DismissedRegId = dismissedRegId,
                FielderRegId = input.IsWicket && input.FielderRegId is > 0 ? input.FielderRegId : null,
                CreatedAtUtc = IstTime.UtcNow
            };

            db.BallEvents.Add(ball);

            // Recompute innings totals from this ball
            var totalRuns = CricketScoringCalculator.TotalRunsOnBall(runsOffBat, input.ExtraType, extraRuns);
            innings.Runs += totalRuns;
            innings.Extras += extraRuns;
            if (isLegal) innings.LegalBalls += 1;
            if (input.IsWicket) innings.Wickets += 1;

            // Strike rotation on running runs
            if (CricketScoringCalculator.ShouldSwapStrikeOnBall(runsOffBat, input.ExtraType, extraRuns))
            {
                (innings.StrikerRegId, innings.NonStrikerRegId) = (innings.NonStrikerRegId, innings.StrikerRegId);
            }

            // Clear dismissed batter slot (so scorer picks the next batter)
            if (input.IsWicket && dismissedRegId.HasValue)
            {
                if (innings.StrikerRegId == dismissedRegId) innings.StrikerRegId = null;
                else if (innings.NonStrikerRegId == dismissedRegId) innings.NonStrikerRegId = null;
            }

            // Over complete? Swap strike & prompt new bowler
            var overJustEnded = isLegal && innings.LegalBalls % 6 == 0;
            if (overJustEnded)
            {
                (innings.StrikerRegId, innings.NonStrikerRegId) = (innings.NonStrikerRegId, innings.StrikerRegId);
                innings.BowlerRegId = null;
            }

            // Determine celebration banner
            eventBanner = input.IsWicket
                ? "WICKET"
                : runsOffBat == 6
                    ? "SIX"
                    : runsOffBat == 4
                        ? "FOUR"
                        : overJustEnded
                            ? "OVER"
                            : null;

            // Check innings / match completion
            var maxBalls = match.OversPerInnings * 6;
            var chaseWon = innings.InningsNo == 2 && innings.TargetRuns.HasValue && innings.Runs >= innings.TargetRuns.Value;
            var allOut = innings.Wickets >= innings.MaxWickets;
            var oversDone = innings.LegalBalls >= maxBalls;

            if (chaseWon || allOut || oversDone)
            {
                innings.IsCompleted = true;
                if (innings.InningsNo == 1)
                {
                    var secondSquadCount = await GetSquadCountAsync(innings.BowlingTeamId, cancellationToken);
                    db.MatchInnings.Add(new MatchInnings
                    {
                        MatchId = match.MatchId,
                        InningsNo = 2,
                        BattingTeamId = innings.BowlingTeamId,
                        BowlingTeamId = innings.BattingTeamId,
                        TargetRuns = innings.Runs + 1,
                        MaxWickets = secondSquadCount >= 2 ? Math.Clamp(secondSquadCount - 1, 1, 10) : 10
                    });
                    match.CurrentInningsNo = 2;
                    eventBanner = "INNINGS_BREAK";
                }
                else
                {
                    var i1 = match.Innings.First(i => i.InningsNo == 1);
                    var team1Name = i1.BattingTeamId == match.TeamAId ? match.TeamA.TeamName : match.TeamB.TeamName;
                    var team2Name = innings.BattingTeamId == match.TeamAId ? match.TeamA.TeamName : match.TeamB.TeamName;
                    var (winnerId, resText) = CricketScoringCalculator.ComputeResult(
                        i1.BattingTeamId, team1Name, i1.Runs,
                        innings.BattingTeamId, team2Name, innings.Runs,
                        innings.Wickets, innings.MaxWickets, maxBalls, innings.LegalBalls);

                    match.Status = MatchStatus.Completed;
                    match.WinnerTeamId = winnerId;
                    match.ResultText = resText;
                    completedNow = true;
                    resultText = resText;
                    eventBanner = "MATCH_WIN";
                }
            }

            match.UpdatedAtUtc = IstTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new ScoringActionResult(true, EventBanner: eventBanner);
        });

        if (!outcome.Succeeded) return outcome;

        if (completedNow)
        {
            await audit.LogAsync(
                AuditActions.MatchCompleted,
                "Match",
                matchId.ToString(CultureInfo.InvariantCulture),
                new { result = resultText },
                adminId,
                ipHash,
                cancellationToken);
        }

        return new ScoringActionResult(true, EventBanner: eventBanner, State: await GetLiveStateByIdAsync(matchId, cancellationToken));
    }

    public async Task<ScoringActionResult> UndoLastBallAsync(int matchId, CancellationToken cancellationToken = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var outcome = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var match = await db.Matches
                .Include(m => m.Innings)
                .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);

            if (match is null) return new ScoringActionResult(false, "Match not found.");

            var current = match.Innings.FirstOrDefault(i => i.InningsNo == match.CurrentInningsNo);
            if (current is null) return new ScoringActionResult(false, "No innings to undo.");

            var currentBalls = await db.BallEvents
                .Where(b => b.InningsId == current.InningsId)
                .OrderBy(b => b.SequenceNo)
                .ToListAsync(cancellationToken);

            // If innings 2 hasn't bowled a ball yet, roll back to innings 1!
            if (currentBalls.Count == 0 && match.CurrentInningsNo == 2)
            {
                db.MatchInnings.Remove(current);
                var i1 = match.Innings.First(i => i.InningsNo == 1);
                i1.IsCompleted = false;
                match.CurrentInningsNo = 1;
                current = i1;

                currentBalls = await db.BallEvents
                    .Where(b => b.InningsId == i1.InningsId)
                    .OrderBy(b => b.SequenceNo)
                    .ToListAsync(cancellationToken);
            }

            if (currentBalls.Count == 0)
                return new ScoringActionResult(false, "No balls recorded yet to undo.");

            var removed = currentBalls[^1];
            db.BallEvents.Remove(removed);
            currentBalls.RemoveAt(currentBalls.Count - 1);

            // Recompute totals cleanly from remaining events
            current.Runs = currentBalls.Sum(b => CricketScoringCalculator.TotalRunsOnBall(b.RunsOffBat, b.ExtraType, b.ExtraRuns));
            current.Extras = currentBalls.Sum(b => b.ExtraRuns);
            current.LegalBalls = currentBalls.Count(b => b.IsLegalBall);
            current.Wickets = currentBalls.Count(b => b.IsWicket);
            current.IsCompleted = false;

            // Restore exact crease state before the undone ball
            current.StrikerRegId = removed.StrikerRegId;
            current.NonStrikerRegId = removed.NonStrikerRegId;
            current.BowlerRegId = removed.BowlerRegId;

            if (match.Status == MatchStatus.Completed)
            {
                match.Status = MatchStatus.Live;
                match.WinnerTeamId = null;
                match.ResultText = null;
            }

            match.UpdatedAtUtc = IstTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new ScoringActionResult(true, EventBanner: "UNDO");
        });

        if (!outcome.Succeeded) return outcome;
        return new ScoringActionResult(true, EventBanner: "UNDO", State: await GetLiveStateByIdAsync(matchId, cancellationToken));
    }

    public async Task<ScoringActionResult> EndInningsEarlyAsync(
        int matchId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var match = await db.Matches
            .Include(m => m.TeamA)
            .Include(m => m.TeamB)
            .Include(m => m.Innings)
            .FirstOrDefaultAsync(m => m.MatchId == matchId, cancellationToken);

        if (match is null) return new ScoringActionResult(false, "Match not found.");
        if (match.Status != MatchStatus.Live) return new ScoringActionResult(false, "Match is not live.");

        var current = match.Innings.FirstOrDefault(i => i.InningsNo == match.CurrentInningsNo);
        if (current is null) return new ScoringActionResult(false, "Active innings not found.");

        current.IsCompleted = true;
        string banner;
        if (current.InningsNo == 1)
        {
            var secondSquadCount = await GetSquadCountAsync(current.BowlingTeamId, cancellationToken);
            db.MatchInnings.Add(new MatchInnings
            {
                MatchId = match.MatchId,
                InningsNo = 2,
                BattingTeamId = current.BowlingTeamId,
                BowlingTeamId = current.BattingTeamId,
                TargetRuns = current.Runs + 1,
                MaxWickets = secondSquadCount >= 2 ? Math.Clamp(secondSquadCount - 1, 1, 10) : 10
            });
            match.CurrentInningsNo = 2;
            banner = "INNINGS_BREAK";
        }
        else
        {
            var i1 = match.Innings.First(i => i.InningsNo == 1);
            var t1 = i1.BattingTeamId == match.TeamAId ? match.TeamA.TeamName : match.TeamB.TeamName;
            var t2 = current.BattingTeamId == match.TeamAId ? match.TeamA.TeamName : match.TeamB.TeamName;
            var (winnerId, resText) = CricketScoringCalculator.ComputeResult(
                i1.BattingTeamId, t1, i1.Runs,
                current.BattingTeamId, t2, current.Runs,
                current.Wickets, current.MaxWickets, match.OversPerInnings * 6, current.LegalBalls);

            match.Status = MatchStatus.Completed;
            match.WinnerTeamId = winnerId;
            match.ResultText = resText;
            banner = "MATCH_WIN";

            await audit.LogAsync(
                AuditActions.MatchCompleted,
                "Match",
                matchId.ToString(CultureInfo.InvariantCulture),
                new { result = resText, endedEarly = true },
                adminId,
                ipHash,
                cancellationToken);
        }

        match.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return new ScoringActionResult(true, EventBanner: banner, State: await GetLiveStateByIdAsync(matchId, cancellationToken));
    }

    public async Task<LiveMatchState?> GetLiveStateByIdAsync(int matchId, CancellationToken cancellationToken = default)
    {
        var match = await LoadMatchGraphAsync(m => m.MatchId == matchId, cancellationToken);
        return match is null ? null : await BuildLiveStateAsync(match, cancellationToken);
    }

    public async Task<LiveMatchState?> GetLiveStateByCodeAsync(string publicCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicCode)) return null;
        var norm = publicCode.Trim().ToUpperInvariant();
        var match = await LoadMatchGraphAsync(m => m.PublicCode == norm, cancellationToken);
        return match is null ? null : await BuildLiveStateAsync(match, cancellationToken);
    }

    public async Task<TournamentStandingsViewModel?> GetStandingsAsync(int tournamentId, CancellationToken cancellationToken = default)
    {
        var tournament = await db.Tournaments.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TournamentId == tournamentId, cancellationToken);
        if (tournament is null) return null;

        var teams = await db.AuctionTeams
            .AsNoTracking()
            .Where(t => t.Auction.TournamentId == tournamentId)
            .OrderBy(t => t.TeamId)
            .ToListAsync(cancellationToken);

        var matches = await db.Matches
            .AsNoTracking()
            .Include(m => m.Innings)
            .ThenInclude(i => i.Balls)
            .Where(m => m.TournamentId == tournamentId && m.Status == MatchStatus.Completed)
            .ToListAsync(cancellationToken);

        var teamStats = teams.ToDictionary(t => t.TeamId, _ => new TeamStandingAcc());
        var batStats = new Dictionary<long, PlayerStatAcc>();
        var bowlStats = new Dictionary<long, PlayerStatAcc>();
        var teamByReg = new Dictionary<long, (string Name, string Color)>();

        var playerNames = new Dictionary<long, string>();
        var allRegIds = matches.SelectMany(m => m.Innings).SelectMany(i => i.Balls)
            .SelectMany(b => new[] { b.StrikerRegId, b.BowlerRegId })
            .Distinct()
            .ToList();

        if (allRegIds.Count > 0)
        {
            playerNames = await db.Registrations.AsNoTracking()
                .Where(r => allRegIds.Contains(r.RegistrationId))
                .ToDictionaryAsync(r => r.RegistrationId, r => r.FullName, cancellationToken);
        }

        foreach (var match in matches)
        {
            var maxBalls = match.OversPerInnings * 6;
            if (teamStats.TryGetValue(match.TeamAId, out var sa)) sa.Played += 1;
            if (teamStats.TryGetValue(match.TeamBId, out var sb)) sb.Played += 1;

            if (match.WinnerTeamId is int wid)
            {
                if (teamStats.TryGetValue(wid, out var win)) { win.Won += 1; win.Points += 2; }
                var loserId = wid == match.TeamAId ? match.TeamBId : match.TeamAId;
                if (teamStats.TryGetValue(loserId, out var los)) los.Lost += 1;
            }
            else
            {
                if (teamStats.TryGetValue(match.TeamAId, out var ta)) { ta.Tied += 1; ta.Points += 1; }
                if (teamStats.TryGetValue(match.TeamBId, out var tb)) { tb.Tied += 1; tb.Points += 1; }
            }

            foreach (var inn in match.Innings)
            {
                var batTeam = teams.FirstOrDefault(t => t.TeamId == inn.BattingTeamId);
                var bowlTeam = teams.FirstOrDefault(t => t.TeamId == inn.BowlingTeamId);

                // For NRR: all-out counts as full quota of overs
                var effectiveBalls = inn.Wickets >= inn.MaxWickets ? maxBalls : inn.LegalBalls;
                if (teamStats.TryGetValue(inn.BattingTeamId, out var bt))
                {
                    bt.RunsFor += inn.Runs;
                    bt.BallsFor += effectiveBalls;
                }
                if (teamStats.TryGetValue(inn.BowlingTeamId, out var bl))
                {
                    bl.RunsAgainst += inn.Runs;
                    bl.BallsAgainst += effectiveBalls;
                }

                var battersThisMatch = new HashSet<long>();
                var bowlersThisMatch = new HashSet<long>();
                foreach (var b in inn.Balls)
                {
                    if (!batStats.TryGetValue(b.StrikerRegId, out var bp)) batStats[b.StrikerRegId] = bp = new PlayerStatAcc();
                    bp.Runs += b.RunsOffBat;
                    if (b.ExtraType != ExtraType.Wide) bp.Balls += 1;
                    if (battersThisMatch.Add(b.StrikerRegId)) bp.Matches += 1;
                    if (batTeam is not null) teamByReg[b.StrikerRegId] = (batTeam.TeamName, batTeam.ColorHex);

                    if (!bowlStats.TryGetValue(b.BowlerRegId, out var bw)) bowlStats[b.BowlerRegId] = bw = new PlayerStatAcc();
                    if (b.ExtraType is not (ExtraType.Bye or ExtraType.LegBye))
                        bw.Runs += b.RunsOffBat + b.ExtraRuns;
                    if (b.IsLegalBall) bw.Balls += 1;
                    if (b.IsWicket && b.WicketType.CreditsBowler()) bw.Wickets += 1;
                    if (bowlersThisMatch.Add(b.BowlerRegId)) bw.Matches += 1;
                    if (bowlTeam is not null) teamByReg[b.BowlerRegId] = (bowlTeam.TeamName, bowlTeam.ColorHex);
                }
            }
        }

        var pointsTable = teams.Select(t =>
        {
            var s = teamStats[t.TeamId];
            var nrr = CricketScoringCalculator.CalculateNetRunRate(s.RunsFor, s.BallsFor, s.RunsAgainst, s.BallsAgainst);
            return new StandingsTeamRow(t.TeamId, t.TeamName, t.ColorHex, t.CaptainName, s.Played, s.Won, s.Lost, s.Tied, s.Points, nrr);
        })
        .OrderByDescending(r => r.Points)
        .ThenByDescending(r => r.NetRunRate)
        .ThenBy(r => r.TeamName)
        .ToList();

        var orangeCap = batStats
            .Where(kv => kv.Value.Runs > 0)
            .OrderByDescending(kv => kv.Value.Runs)
            .ThenBy(kv => kv.Value.Balls)
            .Take(5)
            .Select(kv =>
            {
                var team = teamByReg.TryGetValue(kv.Key, out var tm) ? tm : (Name: "-", Color: "#15803d");
                var sr = CricketScoringCalculator.CalculateStrikeRate(kv.Value.Runs, kv.Value.Balls);
                return new PlayerLeaderboardRow(
                    kv.Key,
                    playerNames.GetValueOrDefault(kv.Key, "Player"),
                    team.Name,
                    team.Color,
                    kv.Value.Matches,
                    kv.Value.Runs,
                    $"SR {sr:0.0}");
            })
            .ToList();

        var purpleCap = bowlStats
            .Where(kv => kv.Value.Wickets > 0)
            .OrderByDescending(kv => kv.Value.Wickets)
            .ThenBy(kv => CricketScoringCalculator.CalculateEconomy(kv.Value.Runs, kv.Value.Balls))
            .Take(5)
            .Select(kv =>
            {
                var team = teamByReg.TryGetValue(kv.Key, out var tm) ? tm : (Name: "-", Color: "#15803d");
                var eco = CricketScoringCalculator.CalculateEconomy(kv.Value.Runs, kv.Value.Balls);
                return new PlayerLeaderboardRow(
                    kv.Key,
                    playerNames.GetValueOrDefault(kv.Key, "Player"),
                    team.Name,
                    team.Color,
                    kv.Value.Matches,
                    kv.Value.Wickets,
                    $"Econ {eco:0.00}");
            })
            .ToList();

        return new TournamentStandingsViewModel(tournament.TournamentId, tournament.Name, pointsTable, orangeCap, purpleCap);
    }

    private async Task<CricketMatch?> LoadMatchGraphAsync(
        System.Linq.Expressions.Expression<Func<CricketMatch, bool>> predicate,
        CancellationToken cancellationToken)
    {
        return await db.Matches
            .AsNoTracking()
            .Include(m => m.Tournament)
            .Include(m => m.TeamA)
            .Include(m => m.TeamB)
            .Include(m => m.TossWinnerTeam)
            .Include(m => m.Innings)
                .ThenInclude(i => i.Balls)
            .FirstOrDefaultAsync(predicate, cancellationToken);
    }

    private async Task<LiveMatchState> BuildLiveStateAsync(CricketMatch match, CancellationToken cancellationToken)
    {
        var teamASquad = await LoadTeamSquadAsync(match.TeamAId, cancellationToken);
        var teamBSquad = await LoadTeamSquadAsync(match.TeamBId, cancellationToken);

        var nameLookup = teamASquad.Concat(teamBSquad)
            .GroupBy(p => p.RegistrationId)
            .ToDictionary(g => g.Key, g => g.First().FullName);

        InningsScorecardState? i1State = null;
        InningsScorecardState? i2State = null;

        var i1 = match.Innings.FirstOrDefault(i => i.InningsNo == 1);
        var i2 = match.Innings.FirstOrDefault(i => i.InningsNo == 2);

        if (i1 is not null) i1State = BuildInningsState(match, i1, nameLookup);
        if (i2 is not null) i2State = BuildInningsState(match, i2, nameLookup);

        var active = match.CurrentInningsNo == 2 ? i2State : i1State;
        var batSquadRaw = active is null ? [] : (active.BattingTeamId == match.TeamAId ? teamASquad : teamBSquad);
        var bowlSquadRaw = active is null ? [] : (active.BowlingTeamId == match.TeamAId ? teamASquad : teamBSquad);

        var outSet = active?.Batters.Where(b => b.IsOut).Select(b => b.RegistrationId).ToHashSet() ?? [];
        var batSquad = batSquadRaw.Select(p => p with { IsOut = outSet.Contains(p.RegistrationId) }).ToList();

        int? runsNeeded = null;
        int? ballsRem = null;
        decimal? rrr = null;
        if (i2State is not null && i2State.TargetRuns.HasValue)
        {
            var maxBalls = match.OversPerInnings * 6;
            runsNeeded = Math.Max(0, i2State.TargetRuns.Value - i2State.Runs);
            ballsRem = Math.Max(0, maxBalls - i2State.LegalBalls);
            rrr = CricketScoringCalculator.CalculateRequiredRate(i2State.TargetRuns.Value, i2State.Runs, maxBalls, i2State.LegalBalls);
        }

        string? tossSummary = null;
        if (match.TossWinnerTeam is not null && match.TossDecision.HasValue)
        {
            tossSummary = $"{match.TossWinnerTeam.TeamName} won the toss & chose to {match.TossDecision.Value.Display().ToLowerInvariant()}";
        }

        var needsOpeners = match.Status == MatchStatus.Live && active is not null && !active.IsCompleted &&
                           active.LegalBalls == 0 && active.RecentBalls.Count == 0 &&
                           (!active.StrikerRegId.HasValue || !active.NonStrikerRegId.HasValue);

        var needsNewBatter = match.Status == MatchStatus.Live && active is not null && !active.IsCompleted &&
                             !needsOpeners && (!active.StrikerRegId.HasValue || !active.NonStrikerRegId.HasValue);

        var needsNewBowler = match.Status == MatchStatus.Live && active is not null && !active.IsCompleted &&
                             !active.BowlerRegId.HasValue;

        var lastBall = active is { RecentBalls.Count: > 0 } ? active.RecentBalls[^1].Label : null;

        return new LiveMatchState(
            match.MatchId,
            match.TournamentId,
            match.Tournament.Name,
            match.Title,
            match.PublicCode,
            match.TeamAId,
            match.TeamA.TeamName,
            match.TeamA.ColorHex,
            match.TeamBId,
            match.TeamB.TeamName,
            match.TeamB.ColorHex,
            match.OversPerInnings,
            match.Venue,
            match.Status,
            tossSummary,
            match.CurrentInningsNo,
            match.WinnerTeamId,
            match.ResultText,
            runsNeeded,
            ballsRem,
            rrr,
            needsNewBatter,
            needsNewBowler,
            needsOpeners,
            lastBall,
            i1State,
            i2State,
            batSquad,
            bowlSquadRaw);
    }

    private static InningsScorecardState BuildInningsState(
        CricketMatch match,
        MatchInnings inn,
        Dictionary<long, string> names)
    {
        var batTeam = inn.BattingTeamId == match.TeamAId ? match.TeamA : match.TeamB;
        var bowlTeam = inn.BowlingTeamId == match.TeamAId ? match.TeamA : match.TeamB;

        var ordered = inn.Balls.OrderBy(b => b.SequenceNo).ToList();
        var batMap = new Dictionary<long, BatterAcc>();
        var batOrder = new List<long>();
        var bowlMap = new Dictionary<long, BowlerAcc>();
        var bowlOrder = new List<long>();
        var fow = new List<FallOfWicketItem>();

        BatterAcc GetBat(long id)
        {
            if (!batMap.TryGetValue(id, out var acc))
            {
                batMap[id] = acc = new BatterAcc();
                batOrder.Add(id);
            }
            return acc;
        }
        BowlerAcc GetBowl(long id)
        {
            if (!bowlMap.TryGetValue(id, out var acc))
            {
                bowlMap[id] = acc = new BowlerAcc();
                bowlOrder.Add(id);
            }
            return acc;
        }

        // Track maidens per (overNo, bowlerRegId)
        var overRuns = new Dictionary<(int OverNo, long BowlerId), (int Balls, int Runs)>();
        var runningScore = 0;
        var legalCount = 0;
        var wktCount = 0;

        foreach (var b in ordered)
        {
            var striker = GetBat(b.StrikerRegId);
            GetBat(b.NonStrikerRegId); // ensure non-striker appears in batting order

            striker.Runs += b.RunsOffBat;
            if (b.ExtraType != ExtraType.Wide) striker.Balls += 1;
            if (b.RunsOffBat == 4) striker.Fours += 1;
            if (b.RunsOffBat == 6) striker.Sixes += 1;

            var bowler = GetBowl(b.BowlerRegId);
            var conceded = b.ExtraType is ExtraType.Bye or ExtraType.LegBye ? 0 : b.RunsOffBat + b.ExtraRuns;
            bowler.Runs += conceded;
            if (b.IsLegalBall)
            {
                bowler.LegalBalls += 1;
                legalCount += 1;
            }

            var key = (b.OverNo, b.BowlerRegId);
            var curOver = overRuns.GetValueOrDefault(key);
            overRuns[key] = (curOver.Balls + (b.IsLegalBall ? 1 : 0), curOver.Runs + conceded);

            runningScore += CricketScoringCalculator.TotalRunsOnBall(b.RunsOffBat, b.ExtraType, b.ExtraRuns);

            if (b.IsWicket)
            {
                wktCount += 1;
                var outId = b.DismissedRegId ?? b.StrikerRegId;
                var outBat = GetBat(outId);
                outBat.IsOut = true;
                var bowlerName = names.GetValueOrDefault(b.BowlerRegId, "Bowler");
                var fielderName = b.FielderRegId.HasValue ? names.GetValueOrDefault(b.FielderRegId.Value, "Fielder") : null;
                outBat.DismissalText = b.WicketType switch
                {
                    WicketType.Caught => fielderName is not null ? $"c {fielderName} b {bowlerName}" : $"c & b {bowlerName}",
                    WicketType.Stumped => fielderName is not null ? $"st {fielderName} b {bowlerName}" : $"st b {bowlerName}",
                    WicketType.RunOut => fielderName is not null ? $"run out ({fielderName})" : "run out",
                    WicketType.RetiredOut => "retired out",
                    _ => $"{b.WicketType.ShortLabel()} {bowlerName}"
                };

                if (b.WicketType.CreditsBowler()) bowler.Wickets += 1;

                fow.Add(new FallOfWicketItem(
                    wktCount,
                    runningScore,
                    CricketScoringCalculator.FormatOvers(legalCount),
                    names.GetValueOrDefault(outId, "Batter")));
            }
        }

        // Compute maidens
        foreach (var kv in overRuns)
        {
            if (kv.Value.Balls == 6 && kv.Value.Runs == 0 && bowlMap.TryGetValue(kv.Key.BowlerId, out var ba))
                ba.Maidens += 1;
        }

        // Ensure current crease batters/bowler appear even before facing a ball
        if (inn.StrikerRegId.HasValue) GetBat(inn.StrikerRegId.Value);
        if (inn.NonStrikerRegId.HasValue) GetBat(inn.NonStrikerRegId.Value);
        if (inn.BowlerRegId.HasValue) GetBowl(inn.BowlerRegId.Value);

        var batters = batOrder.Select(id =>
        {
            var acc = batMap[id];
            var onStrike = !inn.IsCompleted && inn.StrikerRegId == id;
            var atCrease = !inn.IsCompleted && (inn.StrikerRegId == id || inn.NonStrikerRegId == id);
            return new BatterScoreRow(
                id,
                names.GetValueOrDefault(id, "Batter"),
                onStrike,
                atCrease,
                acc.IsOut,
                acc.IsOut ? acc.DismissalText : (atCrease ? "batting" : "not out"),
                acc.Runs,
                acc.Balls,
                acc.Fours,
                acc.Sixes,
                CricketScoringCalculator.CalculateStrikeRate(acc.Runs, acc.Balls));
        }).ToList();

        var bowlers = bowlOrder.Select(id =>
        {
            var acc = bowlMap[id];
            return new BowlerScoreRow(
                id,
                names.GetValueOrDefault(id, "Bowler"),
                !inn.IsCompleted && inn.BowlerRegId == id,
                CricketScoringCalculator.FormatOvers(acc.LegalBalls),
                acc.Maidens,
                acc.Runs,
                acc.Wickets,
                CricketScoringCalculator.CalculateEconomy(acc.Runs, acc.LegalBalls));
        }).ToList();

        var currentOverNo = inn.LegalBalls / 6;
        var chips = ordered.Select(b =>
        {
            var label = CricketScoringCalculator.BallChipLabel(b.RunsOffBat, b.ExtraType, b.ExtraRuns, b.IsWicket);
            var tone = b.IsWicket ? "wicket"
                : b.RunsOffBat == 6 ? "six"
                : b.RunsOffBat == 4 ? "four"
                : b.ExtraType is ExtraType.Wide or ExtraType.NoBall or ExtraType.Bye or ExtraType.LegBye ? "extra"
                : b.RunsOffBat == 0 ? "dot"
                : "run";
            return new BallChipItem(
                b.BallId, b.SequenceNo, b.OverNo, b.BallInOver, label, tone,
                CricketScoringCalculator.TotalRunsOnBall(b.RunsOffBat, b.ExtraType, b.ExtraRuns),
                b.IsWicket, b.IsLegalBall);
        }).ToList();

        var curOverBalls = chips.Where(c => c.OverNo == currentOverNo).ToList();
        var recentBalls = chips.TakeLast(12).ToList();

        return new InningsScorecardState(
            inn.InningsId,
            inn.InningsNo,
            inn.BattingTeamId,
            batTeam.TeamName,
            batTeam.ColorHex,
            inn.BowlingTeamId,
            bowlTeam.TeamName,
            bowlTeam.ColorHex,
            inn.Runs,
            inn.Wickets,
            inn.LegalBalls,
            CricketScoringCalculator.FormatOvers(inn.LegalBalls),
            inn.Extras,
            inn.TargetRuns,
            inn.MaxWickets,
            inn.IsCompleted,
            CricketScoringCalculator.CalculateRunRate(inn.Runs, inn.LegalBalls),
            inn.StrikerRegId,
            inn.NonStrikerRegId,
            inn.BowlerRegId,
            batters,
            bowlers,
            fow,
            curOverBalls,
            recentBalls);
    }

    private async Task<List<SquadPlayerOption>> LoadTeamSquadAsync(int teamId, CancellationToken cancellationToken)
    {
        var captainId = await db.AuctionTeams
            .AsNoTracking()
            .Where(t => t.TeamId == teamId)
            .Select(t => t.CaptainRegistrationId)
            .FirstOrDefaultAsync(cancellationToken);

        return await db.AuctionLots
            .AsNoTracking()
            .Where(l => l.SoldToTeamId == teamId && l.Status == AuctionLotStatus.Sold)
            .OrderByDescending(l => l.RegistrationId == captainId)
            .ThenBy(l => l.Registration.FullName)
            .Select(l => new SquadPlayerOption(
                l.RegistrationId,
                l.Registration.RegNumber,
                l.Registration.FullName,
                l.Registration.PlayerRole,
                l.RegistrationId == captainId,
                false))
            .ToListAsync(cancellationToken);
    }

    private Task<int> GetSquadCountAsync(int teamId, CancellationToken cancellationToken)
        => db.AuctionLots.CountAsync(l => l.SoldToTeamId == teamId && l.Status == AuctionLotStatus.Sold, cancellationToken);

    private sealed class BatterAcc
    {
        public int Runs;
        public int Balls;
        public int Fours;
        public int Sixes;
        public bool IsOut;
        public string DismissalText = "";
    }

    private sealed class BowlerAcc
    {
        public int LegalBalls;
        public int Maidens;
        public int Runs;
        public int Wickets;
    }

    private sealed class TeamStandingAcc
    {
        public int Played;
        public int Won;
        public int Lost;
        public int Tied;
        public int Points;
        public int RunsFor;
        public int BallsFor;
        public int RunsAgainst;
        public int BallsAgainst;
    }

    private sealed class PlayerStatAcc
    {
        public int Matches;
        public int Runs;
        public int Balls;
        public int Wickets;
    }
}

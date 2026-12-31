using RegLink.Domain.Enums;

namespace RegLink.Domain.Helpers;

/// <summary>
/// Pure cricket scoring calculations (overs formatting, run rates, strike rotation, match result, NRR).
/// </summary>
public static class CricketScoringCalculator
{
    public static string FormatOvers(int legalBalls)
    {
        if (legalBalls <= 0) return "0.0";
        return $"{legalBalls / 6}.{legalBalls % 6}";
    }

    public static decimal CalculateRunRate(int runs, int legalBalls)
    {
        if (legalBalls <= 0) return 0m;
        return Math.Round((decimal)runs * 6m / legalBalls, 2);
    }

    public static decimal CalculateRequiredRate(int targetRuns, int currentRuns, int maxLegalBalls, int legalBallsBowled)
    {
        var runsNeeded = targetRuns - currentRuns;
        var ballsLeft = maxLegalBalls - legalBallsBowled;
        if (runsNeeded <= 0) return 0m;
        if (ballsLeft <= 0) return 99.99m;
        return Math.Round((decimal)runsNeeded * 6m / ballsLeft, 2);
    }

    public static decimal CalculateStrikeRate(int runs, int ballsFaced)
    {
        if (ballsFaced <= 0) return 0m;
        return Math.Round((decimal)runs * 100m / ballsFaced, 1);
    }

    public static decimal CalculateEconomy(int runsConceded, int legalBalls)
    {
        if (legalBalls <= 0) return 0m;
        return Math.Round((decimal)runsConceded * 6m / legalBalls, 2);
    }

    public static int TotalRunsOnBall(int runsOffBat, ExtraType extraType, int extraRuns)
        => extraType switch
        {
            ExtraType.Wide => extraRuns,
            ExtraType.NoBall => runsOffBat + extraRuns,
            ExtraType.Bye => extraRuns,
            ExtraType.LegBye => extraRuns,
            _ => runsOffBat
        };

    public static bool ShouldSwapStrikeOnBall(int runsOffBat, ExtraType extraType, int extraRuns)
    {
        var runningRuns = extraType switch
        {
            ExtraType.Wide => Math.Max(0, extraRuns - 1),
            ExtraType.NoBall => runsOffBat + Math.Max(0, extraRuns - 1),
            ExtraType.Bye => extraRuns,
            ExtraType.LegBye => extraRuns,
            _ => runsOffBat
        };

        return runningRuns % 2 == 1;
    }

    public static string BallChipLabel(int runsOffBat, ExtraType extraType, int extraRuns, bool isWicket)
    {
        if (isWicket)
        {
            var extraTag = extraType switch
            {
                ExtraType.Wide => "WD",
                ExtraType.NoBall => "NB",
                _ => string.Empty
            };
            var runs = runsOffBat + (extraType is ExtraType.Bye or ExtraType.LegBye ? extraRuns : 0);
            if (!string.IsNullOrEmpty(extraTag)) return $"{extraTag}+W";
            return runs > 0 ? $"W+{runs}" : "W";
        }

        return extraType switch
        {
            ExtraType.Wide => extraRuns > 1 ? $"{extraRuns}wd" : "WD",
            ExtraType.NoBall => runsOffBat > 0 ? $"{runsOffBat + extraRuns}nb" : (extraRuns > 1 ? $"{extraRuns}nb" : "NB"),
            ExtraType.Bye => $"{extraRuns}b",
            ExtraType.LegBye => $"{extraRuns}lb",
            _ => runsOffBat == 0 ? "•" : runsOffBat.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    public static (int? WinnerTeamId, string ResultText) ComputeResult(
        int innings1TeamId,
        string innings1TeamName,
        int innings1Runs,
        int innings2TeamId,
        string innings2TeamName,
        int innings2Runs,
        int innings2Wickets,
        int maxWickets,
        int maxLegalBalls,
        int innings2LegalBalls)
    {
        if (innings2Runs > innings1Runs)
        {
            var wktsLeft = Math.Max(0, maxWickets - innings2Wickets);
            var ballsLeft = Math.Max(0, maxLegalBalls - innings2LegalBalls);
            var wLabel = wktsLeft == 1 ? "wicket" : "wickets";
            var bLabel = ballsLeft == 1 ? "ball" : "balls";
            return (innings2TeamId, $"{innings2TeamName} won by {wktsLeft} {wLabel} ({ballsLeft} {bLabel} left)");
        }

        if (innings1Runs > innings2Runs)
        {
            var runDiff = innings1Runs - innings2Runs;
            var rLabel = runDiff == 1 ? "run" : "runs";
            return (innings1TeamId, $"{innings1TeamName} won by {runDiff} {rLabel}");
        }

        return (null, "Match Tied!");
    }

    public static decimal CalculateNetRunRate(int runsScored, int ballsFaced, int runsConceded, int ballsBowled)
    {
        var forRate = ballsFaced > 0 ? (decimal)runsScored * 6m / ballsFaced : 0m;
        var againstRate = ballsBowled > 0 ? (decimal)runsConceded * 6m / ballsBowled : 0m;
        return Math.Round(forRate - againstRate, 3);
    }
}

using System.Security.Cryptography;

namespace RegLink.Domain.Helpers;

public enum FixtureFormat
{
    RoundRobin = 1,
    TwoGroups = 2,
    KnockoutRound = 3,
    SemiFinalsTop4 = 4,
    FinalTop2 = 5
}

public sealed record GeneratedFixture(
    int TeamAId,
    int TeamBId,
    string Title,
    int RoundNo,
    int SlotIndex);

/// <summary>
/// Generates balanced cricket tournament schedules (Round-Robin circle method,
/// Two Groups A/B, Knockout Round 1, Semi-Finals from Top 4, and Grand Final from Top 2).
/// </summary>
public static class TournamentFixtureGenerator
{
    public static IReadOnlyList<GeneratedFixture> Generate(
        IReadOnlyList<int> teamIds,
        FixtureFormat format,
        bool shuffle = false)
    {
        if (teamIds.Count < 2)
        {
            return [];
        }

        var ordered = teamIds.ToList();
        if (shuffle && format is not (FixtureFormat.SemiFinalsTop4 or FixtureFormat.FinalTop2))
        {
            ShuffleInPlace(ordered);
        }

        return format switch
        {
            FixtureFormat.RoundRobin => BuildRoundRobin(ordered, prefix: "League", startingMatchNo: 1),
            FixtureFormat.TwoGroups => BuildTwoGroups(ordered),
            FixtureFormat.KnockoutRound => BuildKnockout(ordered),
            FixtureFormat.SemiFinalsTop4 => BuildSemiFinals(ordered),
            FixtureFormat.FinalTop2 => BuildFinal(ordered),
            _ => BuildRoundRobin(ordered, prefix: "Match", startingMatchNo: 1)
        };
    }

    private static List<GeneratedFixture> BuildRoundRobin(List<int> teams, string prefix, int startingMatchNo)
    {
        var results = new List<GeneratedFixture>();
        var list = new List<int?>(teams.Select(t => (int?)t));
        if (list.Count % 2 == 1)
        {
            list.Add(null); // BYE slot for odd team count
        }

        var n = list.Count;
        var rounds = n - 1;
        var half = n / 2;
        var matchNo = startingMatchNo;

        for (var round = 0; round < rounds; round++)
        {
            for (var i = 0; i < half; i++)
            {
                var home = list[i];
                var away = list[n - 1 - i];
                if (home.HasValue && away.HasValue)
                {
                    results.Add(new GeneratedFixture(
                        home.Value,
                        away.Value,
                        $"{prefix} · Match {matchNo} (R{round + 1})",
                        round + 1,
                        matchNo - startingMatchNo));
                    matchNo++;
                }
            }

            // Circle-method rotation: keep index 0 fixed, rotate the rest right by 1.
            var last = list[^1];
            list.RemoveAt(n - 1);
            list.Insert(1, last);
        }

        return results;
    }

    private static List<GeneratedFixture> BuildTwoGroups(List<int> teams)
    {
        if (teams.Count < 4)
        {
            return BuildRoundRobin(teams, "League", 1);
        }

        var groupA = new List<int>();
        var groupB = new List<int>();
        for (var i = 0; i < teams.Count; i++)
        {
            if (i % 2 == 0) groupA.Add(teams[i]);
            else groupB.Add(teams[i]);
        }

        var aFixtures = BuildRoundRobin(groupA, "Group A", 1);
        var bFixtures = BuildRoundRobin(groupB, "Group B", 1);

        // Interleave Group A and Group B matches so teams get rest between games.
        var combined = new List<GeneratedFixture>(aFixtures.Count + bFixtures.Count);
        var max = Math.Max(aFixtures.Count, bFixtures.Count);
        var slot = 0;
        for (var i = 0; i < max; i++)
        {
            if (i < aFixtures.Count)
            {
                combined.Add(aFixtures[i] with { SlotIndex = slot++ });
            }
            if (i < bFixtures.Count)
            {
                combined.Add(bFixtures[i] with { SlotIndex = slot++ });
            }
        }

        return combined;
    }

    private static List<GeneratedFixture> BuildKnockout(List<int> teams)
    {
        var results = new List<GeneratedFixture>();
        var pairs = teams.Count / 2;
        var stageLabel = teams.Count switch
        {
            2 => "Final",
            4 => "Semi-Final",
            8 => "Quarter-Final",
            _ => "Knockout"
        };

        for (var i = 0; i < pairs; i++)
        {
            var title = pairs == 1 ? stageLabel : $"{stageLabel} {i + 1}";
            results.Add(new GeneratedFixture(
                teams[i],
                teams[teams.Count - 1 - i],
                title,
                1,
                i));
        }

        return results;
    }

    private static List<GeneratedFixture> BuildSemiFinals(List<int> rankedTeams)
    {
        if (rankedTeams.Count < 4)
        {
            return BuildFinal(rankedTeams);
        }

        return
        [
            new GeneratedFixture(rankedTeams[0], rankedTeams[3], "Semi-Final 1 (#1 vs #4)", 1, 0),
            new GeneratedFixture(rankedTeams[1], rankedTeams[2], "Semi-Final 2 (#2 vs #3)", 1, 1)
        ];
    }

    private static List<GeneratedFixture> BuildFinal(List<int> rankedTeams)
    {
        if (rankedTeams.Count < 2) return [];
        return [new GeneratedFixture(rankedTeams[0], rankedTeams[1], "Grand Final (#1 vs #2)", 1, 0)];
    }

    private static void ShuffleInPlace<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}

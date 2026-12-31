using RegLink.Domain.Helpers;
using Xunit;

namespace RegLink.UnitTests;

public sealed class TournamentFixtureGeneratorTests
{
    [Theory]
    [InlineData(3, 3)]
    [InlineData(4, 6)]
    [InlineData(6, 15)]
    [InlineData(8, 28)]
    public void RoundRobin_GeneratesUniquePairingsAndBalancedRounds(int teamCount, int expectedMatches)
    {
        var teams = Enumerable.Range(1, teamCount).ToList();
        var fixtures = TournamentFixtureGenerator.Generate(teams, FixtureFormat.RoundRobin);

        Assert.Equal(expectedMatches, fixtures.Count);

        // Every pair appears exactly once.
        var pairs = fixtures
            .Select(f => f.TeamAId < f.TeamBId ? (f.TeamAId, f.TeamBId) : (f.TeamBId, f.TeamAId))
            .ToHashSet();
        Assert.Equal(expectedMatches, pairs.Count);

        // No team plays twice in the same round.
        foreach (var roundGroup in fixtures.GroupBy(f => f.RoundNo))
        {
            var seen = new HashSet<int>();
            foreach (var m in roundGroup)
            {
                Assert.True(seen.Add(m.TeamAId), $"Team {m.TeamAId} scheduled twice in round {roundGroup.Key}");
                Assert.True(seen.Add(m.TeamBId), $"Team {m.TeamBId} scheduled twice in round {roundGroup.Key}");
            }
        }
    }

    [Theory]
    [InlineData(6, 6)]
    [InlineData(8, 12)]
    public void TwoGroups_SplitsTeamsEvenlyWithNoCrossGroupMatches(int teamCount, int expectedMatches)
    {
        var teams = Enumerable.Range(1, teamCount).ToList();
        var fixtures = TournamentFixtureGenerator.Generate(teams, FixtureFormat.TwoGroups);

        Assert.Equal(expectedMatches, fixtures.Count);
        foreach (var f in fixtures)
        {
            Assert.Equal(f.TeamAId % 2, f.TeamBId % 2);
        }
    }

    [Fact]
    public void Knockout_SemiFinals_And_Final_CreateExpectedMatchups()
    {
        var eight = Enumerable.Range(1, 8).ToList();
        var qf = TournamentFixtureGenerator.Generate(eight, FixtureFormat.KnockoutRound);
        Assert.Equal(4, qf.Count);
        Assert.All(qf, m => Assert.StartsWith("Quarter-Final", m.Title));

        var sf = TournamentFixtureGenerator.Generate(eight, FixtureFormat.SemiFinalsTop4);
        Assert.Equal(2, sf.Count);
        Assert.Equal((1, 4), (sf[0].TeamAId, sf[0].TeamBId));
        Assert.Equal((2, 3), (sf[1].TeamAId, sf[1].TeamBId));

        var final = TournamentFixtureGenerator.Generate(eight, FixtureFormat.FinalTop2);
        Assert.Single(final);
        Assert.Equal((1, 2), (final[0].TeamAId, final[0].TeamBId));
    }
}

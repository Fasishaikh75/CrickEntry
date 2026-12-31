using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using Xunit;

namespace RegLink.UnitTests;

public sealed class CricketScoringCalculatorTests
{
    [Theory]
    [InlineData(0, "0.0")]
    [InlineData(1, "0.1")]
    [InlineData(5, "0.5")]
    [InlineData(6, "1.0")]
    [InlineData(22, "3.4")]
    public void FormatOvers_ReturnsStandardCricketNotation(int balls, string expected)
    {
        Assert.Equal(expected, CricketScoringCalculator.FormatOvers(balls));
    }

    [Fact]
    public void CalculateRunRate_AndRequiredRate_AreAccurate()
    {
        Assert.Equal(9.00m, CricketScoringCalculator.CalculateRunRate(18, 12));
        Assert.Equal(12.00m, CricketScoringCalculator.CalculateRequiredRate(60, 36, 36, 24));
    }

    [Theory]
    [InlineData(1, ExtraType.None, 0, true)]
    [InlineData(2, ExtraType.None, 0, false)]
    [InlineData(4, ExtraType.None, 0, false)]
    [InlineData(6, ExtraType.None, 0, false)]
    [InlineData(0, ExtraType.Wide, 1, false)]
    [InlineData(0, ExtraType.Wide, 2, true)]
    [InlineData(1, ExtraType.NoBall, 1, true)]
    [InlineData(0, ExtraType.Bye, 1, true)]
    [InlineData(0, ExtraType.LegBye, 2, false)]
    public void ShouldSwapStrikeOnBall_FollowsCricketRules(int bat, ExtraType extra, int extraRuns, bool expected)
    {
        Assert.Equal(expected, CricketScoringCalculator.ShouldSwapStrikeOnBall(bat, extra, extraRuns));
    }

    [Fact]
    public void ComputeResult_ReturnsClearWinningMargins()
    {
        var (w1, t1) = CricketScoringCalculator.ComputeResult(1, "Royal Strikers", 80, 2, "Deccan Warriors", 66, 7, 10, 36, 36);
        Assert.Equal(1, w1);
        Assert.Equal("Royal Strikers won by 14 runs", t1);

        var (w2, t2) = CricketScoringCalculator.ComputeResult(1, "Royal Strikers", 60, 2, "Deccan Warriors", 64, 4, 10, 36, 28);
        Assert.Equal(2, w2);
        Assert.Equal("Deccan Warriors won by 6 wickets (8 balls left)", t2);

        var (w3, t3) = CricketScoringCalculator.ComputeResult(1, "A", 50, 2, "B", 50, 5, 10, 36, 36);
        Assert.Null(w3);
        Assert.Equal("Match Tied!", t3);
    }

    [Fact]
    public void CalculateNetRunRate_ComputesCorrectDifference()
    {
        var nrr = CricketScoringCalculator.CalculateNetRunRate(120, 60, 90, 60);
        Assert.Equal(3.000m, nrr);
    }
}

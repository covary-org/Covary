using Covary.Numerics.Predictions;

namespace Covary.Numerics.Tests.Predictions;

public class ScoringRuleTests
{
    [Fact]
    public void Scores_WhenGivenWorkedExample_AreTheMeanOfEachPoint()
    {
        double[] predictions = [0.5, 0.25, 0.8, 1];
        bool[] y = [true, false, true, true];

        // (0.25 + 0.0625 + 0.04 + 0) / 4, and log(2 * 4/3 * 5/4 * 1) / 4
        Assert.Equal(0.088125, ScoringRule.Brier(predictions, y), 1e-16);
        Assert.Equal(Math.Log(10 / 3.0) / 4, ScoringRule.LogLoss(predictions, y), 1e-15);
    }

    [Fact]
    public void Scores_WhenYesAndNoSwap_StayTheSame()
    {
        var random = new Random(1);
        double[] predictions = [.. Enumerable.Range(0, 200).Select(_ => random.Next(1, 1024) / 1024.0)];
        bool[] y = [.. predictions.Select(p => random.NextDouble() < p)];
        double[] others = [.. predictions.Select(p => 1 - p)];
        bool[] swapped = [.. y.Select(value => !value)];

        Assert.Equal(ScoringRule.Brier(predictions, y), ScoringRule.Brier(others, swapped), 1e-15);
        Assert.Equal(ScoringRule.LogLoss(predictions, y), ScoringRule.LogLoss(others, swapped), 1e-15);
    }

    [Fact]
    public void Scores_ForTheTrueProbability_AreTheLowestOnAverage()
    {
        // of ten points three are a yes, so of all single predictions 0.3 is the best
        bool[] y = [true, true, true, false, false, false, false, false, false, false];
        double Brier(double p) => ScoringRule.Brier([.. y.Select(_ => p)], y);
        double LogLoss(double p) => ScoringRule.LogLoss([.. y.Select(_ => p)], y);

        Assert.Equal(0.21, Brier(0.3), 1e-15);
        foreach (var p in new[] { 0, 0.1, 0.29, 0.31, 0.5, 1 })
        {
            Assert.True(Brier(p) > Brier(0.3), $"Brier at {p}");
            Assert.True(LogLoss(p) > LogLoss(0.3), $"log loss at {p}");
        }
    }

    [Fact]
    public void LogLoss_WhenASurePredictionIsWrong_IsInfinity()
    {
        Assert.Equal(double.PositiveInfinity, ScoringRule.LogLoss([0.5, 0], [true, true]));
        Assert.Equal(double.PositiveInfinity, ScoringRule.LogLoss([1, 0.5], [false, true]));

        // sure and right costs nothing, and 1e-300 is not 0
        Assert.Equal(0, ScoringRule.LogLoss([1, 0], [true, false]));
        Assert.Equal(300 * Math.Log(10), ScoringRule.LogLoss([1e-300], [true]), 1e-12);
    }

    [Theory]
    [InlineData(1e-20, 1e-20)] // -log(1 - p) = p + p^2 / 2 + ...
    [InlineData(1e-9, 1.0000000005e-9)]
    [InlineData(1e-300, 1e-300)]
    public void LogLoss_WhenANoWasAlmostCertain_KeepsItsDigits(double p, double expected)
    {
        Assert.Equal(1, ScoringRule.LogLoss([p], [false]) / expected, 1e-15);
    }

    [Fact]
    public void Scores_WhenGivenBadArguments_ThrowNamingThem()
    {
        Func<double[], bool[], double>[] scores =
            [(p, y) => ScoringRule.Brier(p, y), (p, y) => ScoringRule.LogLoss(p, y)];
        foreach (var score in scores)
        {
            Assert.Throws<ArgumentException>("predictions", () => score([], []));
            Assert.Throws<ArgumentException>("predictions", () => score([double.NaN], [true]));
            Assert.Throws<ArgumentException>("y", () => score([0.5], [true, false]));
            Assert.Throws<ArgumentException>("predictions", () => score([1.5], [true]));
        }
    }
}

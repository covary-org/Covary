using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Predictions;

/// <summary>The checks of predictions and their answers y. The name is that of the parameter.</summary>
internal static class PredictionChecks
{
    /// <summary>Checks that every value is finite, and has an answer in y.</summary>
    public static void CheckScores(ReadOnlySpan<double> scores, ReadOnlySpan<bool> y, string name)
    {
        CheckValues(scores, name);
        if (scores.Length != y.Length)
            throw new ArgumentException($"{name} has {scores.Length} values, but y has {y.Length}", nameof(y));
    }

    /// <summary>Checks that every prediction is a probability, and has an answer in y.</summary>
    public static void CheckProbabilities(ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y)
    {
        CheckScores(predictions, y, nameof(predictions));
        CheckFromZeroToOne(predictions, nameof(predictions));
    }

    /// <summary>Checks that y has at least one true and one false.</summary>
    public static void CheckBothOutcomes(ReadOnlySpan<bool> y)
    {
        if (!y.Contains(!y[0]))
            throw new ArgumentException(
                $"y is {y[0]} at every point, but needs at least one true and one false", nameof(y));
    }
}

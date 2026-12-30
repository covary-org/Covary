using Covary.Numerics.Statistics;
using static Covary.Numerics.Predictions.PredictionChecks;
using static Covary.Numerics.SpecialFunctions.SmallArguments;

namespace Covary.Numerics.Predictions;

/// <summary>
/// One number for how good predicted probabilities are, to compare models on the same points. Lower is better. These
/// scoring rules are proper: on average, no prediction scores better than the true probability.
/// </summary>
/// <remarks>
/// The best score depends on how rare a yes is, so compare with that of the share s of yeses given to everyone, which
/// is $s(1 - s)$ for Brier.
/// </remarks>
public static class ScoringRule
{
    /// <summary>
    /// The Brier score, the mean of $(p - y)^2$, where y is 1 for a yes and 0 for a no. It is from 0 to 1, and 0.25 if
    /// every prediction is 0.5.
    /// </summary>
    /// <param name="predictions">Probabilities of a yes, one for each answer.</param>
    /// <param name="y">What happened, in the same order.</param>
    public static double Brier(ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y)
    {
        CheckProbabilities(predictions, y);

        var squares = new double[y.Length];
        for (var i = 0; i < squares.Length; i++)
        {
            var error = y[i] ? 1 - predictions[i] : predictions[i];
            squares[i] = error * error;
        }

        return squares.Mean();
    }

    /// <summary>
    /// The log loss, or cross-entropy: the mean of $-\log(p)$ for a yes and $-\log(1 - p)$ for a no. It is infinity if
    /// a prediction was 0 for a yes or 1 for a no.
    /// </summary>
    /// <param name="predictions">Probabilities of a yes, one for each answer.</param>
    /// <param name="y">What happened, in the same order.</param>
    /// <remarks>It punishes a sure prediction that was wrong much more than <see cref="Brier"/> does.</remarks>
    public static double LogLoss(ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y)
    {
        CheckProbabilities(predictions, y);

        var losses = new double[y.Length];
        for (var i = 0; i < losses.Length; i++)
        {
            // 1 - 1e-20 rounds to 1, and the log of that is 0. LogOnePlus keeps the 1e-20
            losses[i] = y[i] ? -Math.Log(predictions[i]) : -LogOnePlus(-predictions[i]);
            if (double.IsPositiveInfinity(losses[i])) return double.PositiveInfinity;
        }

        return losses.Mean();
    }
}

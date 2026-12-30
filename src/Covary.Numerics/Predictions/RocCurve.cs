using Covary.Numerics.Distributions;
using Covary.Numerics.Regression;
using Covary.Numerics.Statistics;
using static Covary.Numerics.Predictions.PredictionChecks;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Predictions;

/// <summary>
/// The receiver operating characteristic (ROC) curve, which shows how well a score separates yes from no. Every
/// threshold calls the scores from there up a yes, and gives one point: the share of the nos that it gets wrong, and
/// the share of the yeses that it gets right.
/// </summary>
/// <remarks>
/// Only the order of the scores counts, so they need not be probabilities, and 2% for every yes and 1% for every no is
/// perfect. <see cref="Calibration"/> looks at the level. The points that a model was fitted to flatter it, so pass the
/// predictions of <see cref="CrossValidation"/>, or of new points.
/// </remarks>
public sealed class RocCurve
{
    private readonly PairCounts _counts;

    private RocCurve(PairCounts counts, RocPoint[] points)
    {
        _counts = counts;
        Points = points;
    }

    /// <summary>
    /// The area under the curve (AUC): the probability that a random yes has a higher score than a random no, where
    /// equal scores count as half. It is 1 for a perfect order, and 0.5 for one that says nothing.
    /// </summary>
    public double Auc => _counts.Auc;

    /// <summary>
    /// The Gini coefficient of a score, $2 \times \text{AUC} - 1$, also called Somers' D or the accuracy ratio. It is 1
    /// for a perfect order, and 0 for one that says nothing.
    /// </summary>
    public double Gini => 2 * Auc - 1;

    /// <summary>
    /// The curve from (0, 0) to (1, 1), with a point for each different score, from the highest down. The first
    /// threshold is infinity, which calls nothing a yes.
    /// </summary>
    public IReadOnlyList<RocPoint> Points { get; }

    /// <summary>The curve of some scores and their answers, with at least one yes and one no.</summary>
    /// <param name="scores">One for each answer, and higher where a yes is more likely.</param>
    /// <param name="y">What happened, in the same order.</param>
    public static RocCurve Of(ReadOnlySpan<double> scores, ReadOnlySpan<bool> y)
    {
        CheckScores(scores, y, nameof(scores));
        CheckBothOutcomes(y);

        return new RocCurve(PairCounts.Of(scores, y), PointsOf(scores, y));
    }

    // ----- how sure we are of the area ------

    /// <summary>
    /// A confidence interval for the AUC of the population, from DeLong's standard error of the log of the odds
    /// $\log(A / (1 - A))$ of the area A, so it stays between 0 and 1. The points must be independent.
    /// </summary>
    /// <remarks>
    /// It is too narrow if the AUC is near 1 and there are few yeses or nos: with 10 yeses, 1,000
    /// nos and an AUC of 0.99, a 95% interval contains it in about 74% of samples.
    /// </remarks>
    /// <exception cref="CalculationException">
    /// There are fewer than two yeses or two nos. Or the scores separate yes from no, or all are equal, so nothing
    /// shows how much the area varies.
    /// </exception>
    public ConfidenceInterval ConfidenceIntervalForAuc(double confidence)
    {
        CheckInsideZeroToOne(confidence, nameof(confidence));

        var standardError = _counts.StandardError();
        if (standardError == 0)
            throw new CalculationException(
                $"The AUC is {Auc}, and no yes or no differs from the others, so nothing shows how far off it may be");

        // the derivative of log(A / (1 - A)) is 1 / (A * (1 - A)), so a small error of A grows by that
        // an area near 1 has more room below it than above, and the log of the odds has as much on both sides
        var logOdds = Math.Log(Auc / (1 - Auc));
        var margin = Normal.Standard.Quantile((1 + confidence) / 2) * standardError / (Auc * (1 - Auc));
        var curve = new Logistic(mean: 0, scale: 1);

        return new ConfidenceInterval(
            curve.CumulativeProbability(logOdds - margin), curve.CumulativeProbability(logOdds + margin), confidence);
    }

    /// <summary>
    /// A confidence interval for how much higher the AUC of one score is than that of another, the first minus the
    /// second, on the same points. It is that of DeLong's test, so 0 is outside if the p-value is below
    /// <c>1 - confidence</c>.
    /// </summary>
    /// <param name="first">The scores of one model, one for each answer.</param>
    /// <param name="second">The scores of the other model, in the same order.</param>
    /// <param name="y">What happened, in the same order.</param>
    /// <param name="confidence">How often the method works, such as 0.95.</param>
    /// <remarks>
    /// Two scores of the same points are right and wrong together, so their difference is surer than their own
    /// intervals suggest. Near an AUC of 1 with few yeses or nos it is too narrow, as for one score. It does not hold
    /// for a model and the same one with an input more, fitted to these points.
    /// </remarks>
    /// <exception cref="CalculationException">
    /// There are fewer than two yeses or two nos. Or the two shares of pairs won differ by as much for every yes,
    /// and for every no, such as when both scores have the same order, so nothing shows how much the difference varies.
    /// </exception>
    public static ConfidenceInterval ConfidenceIntervalForDifference(
        ReadOnlySpan<double> first, ReadOnlySpan<double> second, ReadOnlySpan<bool> y, double confidence)
    {
        CheckScores(first, y, nameof(first));
        CheckScores(second, y, nameof(second));
        CheckBothOutcomes(y);
        CheckInsideZeroToOne(confidence, nameof(confidence));

        var difference = PairCounts.Of(first, y).Minus(PairCounts.Of(second, y));
        var standardError = difference.StandardError();
        if (standardError == 0)
            throw new CalculationException(
                $"The two areas differ by {difference.Auc}, and the shares of pairs won by as much for every yes and " +
                "every no, such as for two scores in the same order, so nothing shows how far off that may be");

        var margin = Normal.Standard.Quantile((1 + confidence) / 2) * standardError;

        return new ConfidenceInterval(difference.Auc - margin, difference.Auc + margin, confidence);
    }

    private static RocPoint[] PointsOf(ReadOnlySpan<double> scores, ReadOnlySpan<bool> y)
    {
        var sorted = scores.ToArray();
        var answers = y.ToArray();
        Array.Sort(sorted, answers);

        var yeses = y.Count(true);
        var nos = y.Length - yeses;
        var points = new List<RocPoint> { new(double.PositiveInfinity, 0, 0) };
        var (rightYeses, wrongNos) = (0, 0);
        for (var i = sorted.Length - 1; i >= 0; i--)
        {
            if (answers[i]) rightYeses++;
            else wrongNos++;

            // no threshold comes between equal scores, so they move the curve together
            if (i > 0 && sorted[i - 1] == sorted[i]) continue;

            points.Add(new RocPoint(sorted[i], wrongNos / (double)nos, rightYeses / (double)yeses));
        }

        return [.. points];
    }

    /// <summary>
    /// For each yes, how many nos have a lower score, and for each no, how many yeses have a higher one. Equal scores
    /// count as half. The difference between two scores has the differences of their counts.
    /// </summary>
    private sealed record PairCounts(double[] NosBelow, double[] YesesAbove)
    {
        // the counts are whole or end in .5, so their sum has no rounding
        public double Auc => NosBelow.Sum() / ((double)NosBelow.Length * YesesAbove.Length);

        public static PairCounts Of(ReadOnlySpan<double> scores, ReadOnlySpan<bool> y)
        {
            var ranks = SampleStatistics.Ranks(scores, nameof(scores));
            var (all, answers) = (scores.ToArray(), y.ToArray());
            var yeses = all.Where((_, i) => answers[i]).ToArray();
            var nos = all.Where((_, i) => !answers[i]).ToArray();

            // a yes in place 7 of all, and in place 3 of the yeses, has 4 nos below it (Sun and Xu, 2014). Comparing
            // every pair gives the same, in yeses * nos steps
            var yesRanks = SampleStatistics.Ranks<double>(yeses, nameof(scores));
            var noRanks = SampleStatistics.Ranks<double>(nos, nameof(scores));
            var (yes, no) = (0, 0);
            for (var i = 0; i < ranks.Length; i++)
            {
                if (answers[i])
                {
                    yesRanks[yes] = ranks[i] - yesRanks[yes];
                    yes++;
                }
                else
                {
                    noRanks[no] = yeses.Length - (ranks[i] - noRanks[no]);
                    no++;
                }
            }

            return new PairCounts(yesRanks, noRanks);
        }

        public PairCounts Minus(PairCounts other) => new(
            [.. NosBelow.Zip(other.NosBelow, (a, b) => a - b)], [.. YesesAbove.Zip(other.YesesAbove, (a, b) => a - b)]);

        /// <summary>The standard error of the area by DeLong, DeLong and Clarke-Pearson (1988).</summary>
        public double StandardError()
        {
            var (yeses, nos) = (NosBelow.Length, YesesAbove.Length);
            if (yeses < 2 || nos < 2)
                throw new CalculationException(
                    $"At least two yeses and two nos are required, but there are {yeses} and {nos}");

            // the area is the mean over the yeses of the share of nos below each. Other yeses would move it by the
            // variance of those shares / yeses, and other nos by that of theirs / nos
            var variance = NosBelow.SampleVariance() / nos / nos / yeses
                + YesesAbove.SampleVariance() / yeses / yeses / nos;

            return Math.Sqrt(variance);
        }
    }
}

/// <summary>One point of a <see cref="RocCurve"/>, for the scores from the threshold up.</summary>
/// <param name="Threshold">The lowest score that is called a yes.</param>
/// <param name="FalsePositiveRate">The share of the nos that are called a yes, or 1 - specificity.</param>
/// <param name="TruePositiveRate">The share of the yeses that are called a yes, or sensitivity.</param>
public readonly record struct RocPoint(double Threshold, double FalsePositiveRate, double TruePositiveRate);

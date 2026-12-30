using Covary.Numerics.Regression;
using Covary.Numerics.Statistics;
using static Covary.Numerics.Predictions.PredictionChecks;

namespace Covary.Numerics.Predictions;

/// <summary>
/// Whether predicted probabilities are right on average: of the cases that were given about 2%, about 2% should be a
/// yes. It puts the predictions in groups, for a calibration curve (reliability diagram).
/// </summary>
/// <remarks>
/// One group compares the overall averages, which is called calibration in the large. For the slope and intercept of
/// the calibration, use <see cref="LogisticRegression"/> with the log odds of the predictions as x, which are
/// <c>new Logistic(0, 1).Quantile(p)</c>. With a slope below 1, high predictions are too high and low ones too low.
/// </remarks>
public static class Calibration
{
    /// <summary>
    /// Groups with about equal counts, from the lowest predictions to the highest. Equal predictions stay together, so
    /// the counts can differ by more than one.
    /// </summary>
    /// <param name="predictions">Probabilities of a yes, one for each answer.</param>
    /// <param name="y">What happened, in the same order.</param>
    /// <param name="groups">Often 10. At most as many as there are different predictions.</param>
    public static CalibrationGroup[] ByCount(
        ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y, int groups)
    {
        CheckProbabilities(predictions, y);
        ArgumentOutOfRangeException.ThrowIfLessThan(groups, 1);
        var (sorted, answers) = Sort(predictions, y);

        // where each run of equal predictions ends
        int[] ends = [.. Enumerable.Range(1, sorted.Length)
            .Where(end => end == sorted.Length || sorted[end] != sorted[end - 1])];
        if (groups > ends.Length)
            throw new ArgumentOutOfRangeException(
                nameof(groups), groups, $"Only {ends.Length} predictions are different, so at most that many groups");

        var table = new CalibrationGroup[groups];
        var (start, run) = (0, 0);
        for (var group = 0; group < groups; group++)
        {
            // an equal share of what is left, or as near to it as whole runs come. Each later group needs a run too
            var groupsAfter = groups - group - 1;
            var target = start + (sorted.Length - start) / (groupsAfter + 1.0);
            while (ends.Length - run - 1 > groupsAfter
                && Math.Abs(ends[run + 1] - target) < Math.Abs(ends[run] - target)) run++;

            table[group] = GroupOf(sorted, answers, start..ends[run]);
            start = ends[run++];
        }

        return table;
    }

    /// <summary>
    /// The groups between your cuts, such as the grades of a bank. The cuts 0.01 and 0.05 give three groups: up to
    /// 0.01, above that up to 0.05, and above 0.05. A group with no predictions stays in the table, with a count of 0.
    /// </summary>
    /// <param name="predictions">Probabilities of a yes, one for each answer.</param>
    /// <param name="y">What happened, in the same order.</param>
    /// <param name="cuts">Increasing, and between 0 and 1. A prediction on a cut is in the group below it.</param>
    public static CalibrationGroup[] ByCuts(
        ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y, ReadOnlySpan<double> cuts)
    {
        CheckProbabilities(predictions, y);
        for (var i = 0; i < cuts.Length; i++)
        {
            if (cuts[i] is not (> 0 and < 1) || (i > 0 && cuts[i] <= cuts[i - 1]))
                throw new ArgumentException(
                    $"cuts[{i}] is {cuts[i]}, but the cuts must increase, and lie above 0 and below 1", nameof(cuts));
        }

        var (sorted, answers) = Sort(predictions, y);
        var table = new CalibrationGroup[cuts.Length + 1];
        var start = 0;
        for (var group = 0; group < table.Length; group++)
        {
            var end = start;
            while (end < sorted.Length && (group == cuts.Length || sorted[end] <= cuts[group])) end++;

            table[group] = GroupOf(sorted, answers, start..end);
            start = end;
        }

        return table;
    }

    private static (double[] Predictions, bool[] Answers) Sort(ReadOnlySpan<double> predictions, ReadOnlySpan<bool> y)
    {
        var (sorted, answers) = (predictions.ToArray(), y.ToArray());
        Array.Sort(sorted, answers);

        return (sorted, answers);
    }

    private static CalibrationGroup GroupOf(ReadOnlySpan<double> predictions, ReadOnlySpan<bool> answers, Range range)
    {
        var inside = predictions[range];

        if (inside.IsEmpty) return new CalibrationGroup(double.NaN, double.NaN, 0, 0);

        var yeses = answers[range].Count(true);

        return new CalibrationGroup(inside.Mean(), yeses / (double)inside.Length, yeses, inside.Length);
    }
}

/// <summary>Some predictions of about the same size, and how often a yes came true.</summary>
/// <param name="MeanPrediction">The mean of the predicted probabilities, or NaN if there are none.</param>
/// <param name="ActualShare">The share that were a yes, to compare with the mean prediction. NaN if there are none.</param>
/// <param name="Yeses">How many were a yes.</param>
/// <param name="Count">How many predictions there are.</param>
/// <remarks>
/// A share of a few cases varies a lot by chance. <see cref="ConfidenceInterval.ForProportion"/> of Yeses and Count
/// says by how much.
/// </remarks>
public readonly record struct CalibrationGroup(double MeanPrediction, double ActualShare, int Yeses, int Count);

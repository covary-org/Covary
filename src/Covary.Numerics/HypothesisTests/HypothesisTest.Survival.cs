using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Statistics;

namespace Covary.Numerics.HypothesisTests;

// the test of times until an event that has not happened to everybody
public static partial class HypothesisTest
{
    /// <summary>
    /// The log-rank test of whether two or more groups have the same survival function: whether an event, such as a
    /// failure, tends to come sooner in some of them, when it has not happened to everybody yet.
    /// </summary>
    /// <param name="groups">Two or more independent groups, with a time for each subject.</param>
    /// <returns>
    /// $\chi^2$, which compares the events of each group with those expected if all had the same risk, and its p-value.
    /// </returns>
    /// <remarks>
    /// To see which group does better, and by how much, fit a <see cref="KaplanMeier"/> to each. The test is best at
    /// finding a risk that is higher by the same factor at all times. If the curves cross, early and late differences
    /// cancel, and it can miss them.
    /// <para>
    /// Whether a subject is censored must have nothing to do with when its event would have come. Events count as
    /// simultaneous only if their times are exactly equal. For small groups the p-value is small too often, and more so
    /// for many of them: for 5 groups of 5 it is 0.05 or less in 10 to 13% of samples.
    /// </para>
    /// </remarks>
    /// <exception cref="CalculationException">
    /// There are no events, or everybody who is left at the first one has it at that same time, or a group has nobody
    /// left by then.
    /// </exception>
    public static HypothesisTestResult<ChiSquared> LogRank(ReadOnlySpan<SurvivalTime[]> groups)
    {
        if (groups.Length < 2) throw new ArgumentException("At least two groups are required", nameof(groups));
        for (var i = 0; i < groups.Length; i++)
        {
            if (groups[i].Length == 0)
                throw new ArgumentException($"groups[{i}] has no times, but needs at least 1", $"groups[{i}]");
        }

        double[][] times = [.. groups.ToArray().Select(group => TimesInOrder(group))];
        double[] events = TimesInOrder(groups.ToArray().SelectMany(group => group).Where(subject => subject.IsEvent));
        if (events.Length == 0) throw new CalculationException("No event happened in any group");
        for (var i = 0; i < groups.Length; i++)
        {
            if (times[i][^1] < events[0])
                throw new CalculationException(
                    $"Everybody in groups[{i}] was censored before the first event, at {events[0]}, so nothing is " +
                    "known about its risk. Leave it out");
        }

        // at each event time, d of the n subjects still at risk have the event. If all have the same risk, those d are
        // drawn at random from the n, so a group with a share of n_k / n of them expects d * n_k / n of the events
        // how many it gets has a hypergeometric distribution, and the counts of two groups have the covariance
        //   d * (n - d) / (n - 1) * (share_k * [k = l] - share_k * share_l)
        // where [k = l] is 1 if they are the same group, and 0 if not. The times add up as if they were independent
        var expected = new double[groups.Length];
        var covariance = new double[groups.Length, groups.Length];
        var before = new int[groups.Length];
        var shares = new double[groups.Length];
        for (var i = 0; i < events.Length;)
        {
            var time = events[i];
            var first = i;
            while (i < events.Length && events[i] == time) i++;

            var n = 0.0;
            for (var k = 0; k < groups.Length; k++)
            {
                while (before[k] < times[k].Length && times[k][before[k]] < time) before[k]++;
                n += times[k].Length - before[k];
            }

            double d = i - first;
            for (var k = 0; k < groups.Length; k++)
            {
                shares[k] = (times[k].Length - before[k]) / n;
                expected[k] += d * shares[k];
            }

            // if all of them have it, each group gets as many as it has left, and nothing varies
            if (d == n) break;

            var spread = d * (n - d) / (n - 1);
            for (var k = 0; k < groups.Length; k++)
            {
                for (var l = 0; l < groups.Length; l++)
                    covariance[k, l] += spread * shares[k] * ((k == l ? 1 : 0) - shares[l]);
            }
        }

        if (covariance[0, 0] == 0)
            throw new CalculationException(
                $"Everybody still at risk had the event at the same time, {events[0]}, so there is nothing to compare");

        // the differences between observed and expected add up to 0, so one group follows from the others, and has to
        // go. Without the one that varies most, those left depend least on each other
        // chi-squared is then differences^T * covariance^-1 * differences
        var leftOut = Enumerable.Range(0, groups.Length).MaxBy(k => covariance[k, k]);
        int[] kept = [.. Enumerable.Range(0, groups.Length).Where(k => k != leftOut)];
        var observed = groups.ToArray().Select(group => group.Count(subject => subject.IsEvent)).ToArray();
        var differences = Vector<double>.Create(kept.Length, k => observed[kept[k]] - expected[kept[k]]);
        var variance = Matrix<double>.CreateSymmetric(kept.Length, (k, l) => covariance[kept[k], kept[l]]);

        return AboveChiSquared(
            differences.Dot(Cholesky<double>.Factorize(variance).Solve(differences)), degreesOfFreedom: kept.Length);

        static double[] TimesInOrder(IEnumerable<SurvivalTime> subjects) =>
            [.. subjects.Select(subject => subject.Time).Order()];
    }
}

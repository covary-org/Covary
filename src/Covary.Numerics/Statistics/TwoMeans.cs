using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Statistics;

/// <summary>How far apart two means are, for the hypothesis tests and for the interval of the difference.</summary>
internal static class TwoMeans
{
    public static void CheckGroups(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        if (first.Length < 2) throw new ArgumentException("At least two values are required", nameof(first));
        if (second.Length < 2) throw new ArgumentException("At least two values are required", nameof(second));
        CheckFinite(first, nameof(first));
        CheckFinite(second, nameof(second));

        if (Rounding.IsOnlyRounding(first.SampleStandardDeviation(), first.Mean()) &&
            Rounding.IsOnlyRounding(second.SampleStandardDeviation(), second.Mean()))
            throw new CalculationException("first and second do not vary enough to compare");
    }

    /// <summary>The mean of the first group minus that of the second, right also where both are large.</summary>
    public static double DifferenceOfMeans(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        // near 1e12 a double rounds a mean to about 1e-4, and the subtraction would keep that error
        // so first move all values by the same amount, to around 0, where a mean keeps its digits
        var middle = first.Mean();

        return MeanFrom(middle, first) - MeanFrom(middle, second);
    }

    /// <summary>How far the mean of the values is above the origin, to the last digit if it is close.</summary>
    public static double MeanFrom(double origin, ReadOnlySpan<double> values) =>
        DistancesFrom(origin, values).Mean();

    /// <summary>How far each value is above the origin, which is exact if they are close.</summary>
    public static double[] DistancesFrom(double origin, ReadOnlySpan<double> values)
    {
        var distances = new double[values.Length];
        for (var i = 0; i < distances.Length; i++) distances[i] = values[i] - origin;

        return distances;
    }

    /// <summary>The standard error of the difference between two means, and its degrees of freedom.</summary>
    public static (double StandardError, double DegreesOfFreedom) WelchError(
        ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        // a mean of n values has a variance of variance / n, and the errors of the two means are independent
        // so the variance of their difference is the sum of both
        var varianceOfFirst = first.SampleVariance() / first.Length;
        var varianceOfSecond = second.SampleVariance() / second.Length;

        // the variances are estimated, so t is close to a StudentT. With a and b for the two variances above, it has
        // (a + b)^2 / (a^2 / (n1 - 1) + b^2 / (n2 - 1)) degrees of freedom (the Welch-Satterthwaite equation)
        // divide through by (a + b)^2, and only the share that comes from each group is left
        // two groups of 10 with equal shares have 1 / (0.25 / 9 + 0.25 / 9) = 18
        var share = varianceOfFirst / (varianceOfFirst + varianceOfSecond);
        var degreesOfFreedom = 1 / (share * share / (first.Length - 1)
                                    + (1 - share) * (1 - share) / (second.Length - 1));

        return (Math.Sqrt(varianceOfFirst + varianceOfSecond), degreesOfFreedom);
    }
}

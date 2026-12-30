using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression;
using Covary.Tests;
using QuickCheck;

namespace Covary.Numerics.Tests.Regression;

/// <summary>LogisticRegression and PoissonRegression, which share their search.</summary>
public class MostLikelyCurveRules
{
    /// <summary>A point with two inputs. With yes or no, a count above 0 is a yes.</summary>
    internal sealed record Point(int A, int B, int Count, double Exposure);

    /// <summary>
    /// At the most likely curve, what the points have above it and below it adds up to 0, also times each input. There
    /// is no such curve exactly where the line can move for ever and never make a point less likely.
    /// </summary>
    [Fact]
    public void Fit_OfAnswersOrCounts_IsTheMostLikelyOrRefusesWhereNoneIs() =>
        Property.ForAll(Points, Inputs, Generate.Boolean(), AssertIsTheMostLikelyOrRefused).CheckOn(1000);

    private static void AssertIsTheMostLikelyOrRefused(
        Point[] points, (double UnitA, double UnitB, double From) inputs, bool isYesOrNo)
    {
        // these are refused before any work, as there is nothing to compare
        Property.Assume(points.Any(point => point.Count > 0));
        Property.Assume(!isYesOrNo || points.Any(point => point.Count == 0));
        var isRefused = CanMoveForEver(points, isYesOrNo);
        Property.Cover(isRefused, 15, "no curve is the most likely");
        Property.Cover(!isRefused, 40, "one curve is the most likely");
        Property.Cover(Math.Abs(inputs.From) >= 1e6, 20, "small beside large");

        var x = InputsOf(points, inputs);

        if (isRefused)
        {
            Assert.Throws<CalculationException>(() => Fit(x, points, isYesOrNo));
            return;
        }

        var fit = FitUnlessKnownFault(x, points, isYesOrNo);
        Property.Assume(fit is not null);
        var (predict, standardError) = fit!.Value;

        double[][] rows = [.. points.Select(point => new double[] { 1, point.A, point.B })];
        double[] y = [.. points.Select(p => isYesOrNo ? Math.Min(p.Count, 1) : (double)p.Count)];
        double[] means = [.. points.Select((p, i) => predict(x.Row(i)) * (isYesOrNo ? 1 : p.Exposure))];
        double Sum(Func<int, double> term) => Enumerable.Range(0, y.Length).Sum(term);

        // the last step of the search leaves about 1e-10 of each mean
        for (var j = 0; j < 3; j++)
            Assert.Equal(0, Sum(i => (y[i] - means[i]) * rows[i][j]), 1e-8 * Sum(i => y[i]));

        // the fit takes the variances from the step before the last, which leaves about 5 digits
        double[] variances = [.. means.Select(mean => mean * (isYesOrNo ? 1 - mean : 1))];
        var (errorA, errorB) = StandardErrors(points, variances);
        Assert.Equal(1, standardError(0) * inputs.UnitA / errorA, 1e-4);
        Assert.Equal(1, standardError(1) * inputs.UnitB / errorB, 1e-4);
    }

    /// <summary>
    /// With several inputs, a few zeros can stand apart while a billion elsewhere holds the rest. The refusal speaks of
    /// that exactly where it is so.
    /// </summary>
    [Fact]
    public void Fit_OfThreeInputsBesideHugeCounts_SpeaksOfSeparationExactlyWhereItIs() =>
        Property.ForAll(CornerPoints, AssertSpeaksOfSeparationWhereItIs).CheckOn(200);

    private static void AssertSpeaksOfSeparationWhereItIs((int[] X, int Count, double Exposure)[] points)
    {
        // if three points stay where they are, the only move left is their cross product, in whole numbers. Where a
        // move is possible at all, one of these is too
        int[][] rows = [.. points.Select(point => (int[])[1, .. point.X])];
        var moves =
            (from i in Enumerable.Range(0, rows.Length)
             from j in Enumerable.Range(0, i)
             from k in Enumerable.Range(0, j)
             from sign in new[] { -1, 1 }
             select CrossProduct(rows[i], rows[j], rows[k]).Select(step => sign * step))
            .Select(move => rows.Select(row => row.Zip(move, (value, step) => value * step).Sum()).ToArray())
            .Where(changes => changes.Any(change => change != 0)).ToArray();
        Property.Assume(points.Any(point => point.Count > 0));
        Property.Assume(moves.Length > 0);
        var isSeparated = moves.Any(changes =>
            changes.Zip(points, (change, point) => point.Count == 0 ? change <= 0 : change == 0).All(fits => fits));
        Property.Cover(isSeparated, 15, "no curve is the most likely");
        Property.Cover(!isSeparated, 30, "one curve is the most likely");

        var message = "";
        try
        {
            PoissonRegression.Fit(
                Matrix<double>.Create(points.Length, 3, (i, j) => points[i].X[j]),
                [.. points.Select(point => point.Count)],
                [.. points.Select(point => point.Exposure)]);
        }
        catch (CalculationException error)
        {
            message = error.Message;
        }

        Property.Assume(!message.Contains("linear combination"));
        Assert.Equal(isSeparated, message.Contains("separates some zeros"));
    }

    /// <summary>The vector at right angles to three others, from the determinants without one column each.</summary>
    private static int[] CrossProduct(int[] a, int[] b, int[] c)
    {
        return [Without(0), -Without(1), Without(2), -Without(3)];

        int Without(int column)
        {
            int[] left = [.. Enumerable.Range(0, 4).Where(j => j != column)];
            var (i, j, k) = (left[0], left[1], left[2]);

            return a[i] * (b[j] * c[k] - b[k] * c[j]) - a[j] * (b[i] * c[k] - b[k] * c[i])
                + a[k] * (b[i] * c[j] - b[j] * c[i]);
        }
    }

    private static Generator<(int[] X, int Count, double Exposure)[]> CornerPoints { get; } =
        Generate.Between(6, 12).SelectMany(length =>
            Generate.Build(
                Generate.Between(0, 1).Array(3, 3),
                Generate.Frequency(
                    (4, Generate.Constant(0)),
                    (3, Generate.Between(1, 6)),
                    (1, Generate.Elements(1_000_000, 100_000_000, 1_000_000_000))),
                Generate.Elements(1, 0.001, 0.1, 10, 1000),
                (x, count, exposure) => (x, count, exposure)).Array(length, length));

    /// <summary>
    /// The fit, or null where the search does not end beside a count of a million, although there is an answer. That is
    /// very rare, and MostLikelyCurveKnownFaults counts it.
    /// </summary>
    private static (Func<ReadOnlySpan<double>, double> Mean, Func<int, double> StandardError)? FitUnlessKnownFault(
        Matrix<double> x, Point[] points, bool isYesOrNo)
    {
        try
        {
            return Fit(x, points, isYesOrNo);
        }
        catch (CalculationException error)
            when (!isYesOrNo && HasAMillion(points) && error.Message.StartsWith("No answer was found"))
        {
            return null;
        }
    }

    internal static bool HasAMillion(Point[] points) => points.Any(point => point.Count >= 1_000_000);

    /// <summary>Whole numbers times a power of 2, so x is not rounded, and points on a line stay on it.</summary>
    internal static Matrix<double> InputsOf(Point[] points, (double UnitA, double UnitB, double From) inputs) =>
        Matrix<double>.Create(points.Length, 2, (i, j) => j == 0
            ? inputs.UnitA * (inputs.From + points[i].A)
            : inputs.UnitB * points[i].B);

    /// <summary>The mean at a point with two inputs, for an exposure of 1, and the standard error of a slope.</summary>
    private static (Func<ReadOnlySpan<double>, double> Mean, Func<int, double> StandardError) Fit(
        Matrix<double> x, Point[] points, bool isYesOrNo)
    {
        if (isYesOrNo)
        {
            var answers = LogisticRegression.Fit(x, [.. points.Select(point => point.Count > 0)]);
            return (answers.Predict, answers.StandardErrorOfSlope);
        }

        var counts = PoissonRegression.Fit(
            x, [.. points.Select(point => point.Count)], [.. points.Select(point => point.Exposure)]);
        return (counts.Predict, counts.StandardErrorOfSlope);
    }

    /// <summary>The standard errors of both slopes, if the count of point i has the variance v_i.</summary>
    /// <remarks>
    /// Their variances are on the diagonal of the inverse of X^T * V * X, where a row of X is (1, a, b). By Cramer's
    /// rule each is a ratio of determinants, and Cauchy and Binet write those as sums over all pairs and all triangles
    /// of points. Nothing cancels in them, even with a count of 1000 beside a 0.
    /// </remarks>
    private static (double OfA, double OfB) StandardErrors(Point[] points, double[] v)
    {
        double withoutA = 0, withoutB = 0, all = 0;
        for (var i = 0; i < v.Length; i++)
        {
            for (var j = i + 1; j < v.Length; j++)
            {
                var (a, b) = (points[j].A - points[i].A, points[j].B - points[i].B);
                withoutA += v[i] * v[j] * b * b;
                withoutB += v[i] * v[j] * a * a;

                for (var k = j + 1; k < v.Length; k++)
                {
                    var twiceTheArea = a * (points[k].B - points[i].B) - b * (points[k].A - points[i].A);
                    all += v[i] * v[j] * v[k] * twiceTheArea * twiceTheArea;
                }
            }
        }

        return (Math.Sqrt(withoutA / all), Math.Sqrt(withoutB / all));
    }

    // few places, so that many points are at the same one, or on one line
    internal static Generator<Point[]> Points { get; } = Generate.Between(4, 14).SelectMany(length =>
        Generate.Build(
            Generate.Between(-2, 2),
            Generate.Between(-2, 2),
            Generate.Frequency(
                (3, Generate.Constant(0)), (3, Generate.Between(1, 9)), (1, Generate.Elements(1000, 1_000_000))),
            Generate.Elements(1, 0.5, 4, 10, 1000),
            (a, b, count, exposure) => new Point(a, b, count, exposure)).Array(length, length));

    internal static Generator<(double UnitA, double UnitB, double From)> Inputs { get; } =
        Generate.Tuple(PowerOfTwo, PowerOfTwo, HardNumbers.Offset);

    private static Generator<double> PowerOfTwo => Generate.Between(-20, 20).Select(power => Math.ScaleB(1, power));

    /// <summary>
    /// Whether a move of the line, d0 + d1 * a + d2 * b, takes no point where it is less likely. A yes may only go up,
    /// a no or a count of 0 may only go down, and a count above 0 has to stay.
    /// </summary>
    /// <remarks>
    /// If there are such moves, one of them leaves two points where they are, in different places. That makes it the
    /// cross product of (1, a, b) for these two. It is in whole numbers, so nothing is rounded.
    /// </remarks>
    internal static bool CanMoveForEver(Point[] points, bool isYesOrNo)
    {
        var moves =
            from p in points
            from q in points
            where (p.A, p.B) != (q.A, q.B)
            select (Constant: p.A * q.B - p.B * q.A, A: p.B - q.B, B: q.A - p.A);

        // every pair comes in both orders, so the opposite move is here too
        return points.All(point => (point.A, point.B) == (points[0].A, points[0].B)) || moves.Any(move =>
            points.All(point =>
            {
                var change = move.Constant + move.A * point.A + move.B * point.B;
                return point.Count == 0 ? change <= 0 : isYesOrNo ? change >= 0 : change == 0;
            }));
    }
}

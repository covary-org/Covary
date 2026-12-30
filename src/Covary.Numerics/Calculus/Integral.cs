using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Calculus;

/// <summary>
/// The definite integral of a function, $\int_a^b f(x)\,dx$, estimated from its values at many points.
/// </summary>
public static class Integral
{
    // the relative error to aim for
    internal const double Accuracy = 1e-10;

    // halved at once, these are 20, enough for a smooth curve. Their points are at most about 1/90 of the range apart,
    // so few peaks are missed, and their edges at 0.05, 0.1, 0.15 and so on, where corners and jumps often are
    private const int FirstStrips = 10;

    // a wave that repeats 100 times needs about 4,000
    private const int MostStrips = 100_000;

    // how much of the area the rounding of x may decide
    private const double MostRounding = 0.01;

    /// <summary>
    /// Estimates $\int_a^bf(x)\,dx$, the area between f and the x axis, to about 10 digits, and more on a smooth
    /// curve. Area below the axis counts as negative. It can miss a narrow peak, and in an infinite range a wide one
    /// that is far out.
    /// </summary>
    /// <remarks>
    /// In a finite range, a spike narrower than about 1/90 of it can be missed. The answer is then the area without the
    /// spike, often exactly 0, without an error, so split the range there.
    /// <para>
    /// Far from 0 the answer is only as good as the doubles, which are $10^{-10}$ apart at 739000. A jump or steep
    /// slope there can put it off by about 2 of these gaps times its height.
    /// </para>
    /// <para>
    /// An end can be infinite, if f fades like $1 / x^{1.1}$ or faster. Waves that fade slowly throw, as
    /// $\cos(x) / (1 + x^2)$ does. Once f has faded, it counts as 0 where it is NaN or infinite further out. And f
    /// can be infinite at an end, as $1 / \sqrt{x}$ is at 0: if that end is not 0, shift x to put it there.
    /// </para>
    /// <para>
    /// With either kind of end, a peak can be missed if it is narrower than a tenth of its distance to the nearest
    /// finite end, and beyond 1000 a wider one too, so split the range there. If both ends are infinite, the distance
    /// is from 0, and close to 0 a peak narrower than 0.02 can be missed.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>Integral.Between(x => Integral.Between(y => x * y, 0, x), 0, 1)   // a double integral: 1/8</code>
    /// Give the edge of a region as limits. If f jumps to 0 there instead, the answer can be wrong, or 0, without an
    /// error.
    /// </example>
    /// <exception cref="CalculationException">
    /// It does not converge, as for $1 / x$ from 1 to infinity, or 100,000 strips leave an error of over $10^{-10}$ of
    /// the area, counted without signs. Or f is not finite at a point inside the range, or an end is infinite and f
    /// is 0 at every point tried, or the rounding of x could move the area by 1% or more.
    /// </exception>
    public static double Between(Func<double, double> f, double from, double to)
    {
        ArgumentNullException.ThrowIfNull(f);
        CheckNotNaN(from, nameof(from));
        CheckNotNaN(to, nameof(to));

        if (from == to) return 0;
        if (double.IsInfinity(from) && double.IsFinite(to)) return -Between(f, to, from);

        return HasValueAt(f, from) && HasValueAt(f, to)
            ? AddUpStrips(f, from, to, FirstStrips, x => (x, 1)).Area
            : OpenIntegral.Between(f, from, to);
    }

    private static bool HasValueAt(Func<double, double> f, double end) =>
        double.IsFinite(end) && double.IsFinite(f(end));

    /// <summary>
    /// The area, and its size if area below the axis counts as positive. The range can be that of another variable, t.
    /// Then change gives x(t) and dx/dt.
    /// </summary>
    internal static (double Area, double Size) AddUpStrips(
        Func<double, double> f,
        double from,
        double to,
        int firstStrips,
        Func<double, (double X, double Derivative)> change)
    {
        // integration by substitution: the area under f(x) is the area under f(x(t)) * dx/dt
        Point PointAt(double t)
        {
            var (x, derivative) = change(t);
            var value = f.FiniteValueAt(x);
            return new Point(x, value, value * derivative);
        }

        double XAt(double t) => change(t).X;

        // in a narrower strip, points that should be apart may be the same double, and its two estimates agree by
        // accident. Measured at the end furthest from 0, where the gaps between doubles are widest
        var narrowest = Rounding.ShortestStep(Math.Max(Math.Abs(from), Math.Abs(to)));

        // adaptive quadrature: estimate the area of each strip and its error, and halve the worst strips until the
        // total error is small. No strip is trusted before its halves were compared with it, so begin with halves
        // an inner integral can have a range of a few doubles, which is no reason to give up yet
        var strips = CutEvenly(PointAt, from, to, firstStrips)
            .SelectMany(strip => strip.Halve(PointAt))
            .ToList();
        var rounding = 0.0;

        while (true)
        {
            // relative to the sizes, because areas can cancel: sin(x) from 0 to 2 * pi has 2 and -2
            var size = strips.Sum(strip => Math.Abs(strip.Area));
            if (!double.IsFinite(size))
                throw new CalculationException($"f is too large to add up its area from {XAt(from)} to {XAt(to)}");

            var allowedError = Accuracy * size;
            if (strips.Sum(strip => strip.Error) <= allowedError)
            {
                if (rounding > MostRounding * size)
                    throw new CalculationException(
                        $"The rounding of x can move the area from {XAt(from)} to {XAt(to)} by 1% or more. Shift x " +
                        "to put the range near 0, where doubles are closest together");

                return (strips.Sum(strip => strip.Area), size);
            }

            if (strips.Count > MostStrips)
            {
                var thinnest = strips.MinBy(strip => Math.Abs(strip.Right - strip.Left))!;
                throw new CalculationException(
                    $"The integral did not converge after {strips.Count} strips, the narrowest near " +
                    $"{XAt(thinnest.Left)}, where f may grow without limit or change too often. Use a shorter range, " +
                    "or if f calculates in float, use double");
            }

            // if the errors add up to too much, at least one strip has more than an equal share of what is allowed
            // cutting from half a share leaves room for rounding in that sum
            var share = allowedError / strips.Count;
            var next = new List<Strip>();
            foreach (var strip in strips)
            {
                if (strip.Error <= share / 2) next.Add(strip);
                else next.AddRange(Improve(strip, allowedError));
            }

            strips = next;
        }

        Strip[] Improve(Strip strip, double allowedError)
        {
            // x is only known to the gap between two doubles. At 739000 that is 1e-10, and moving a jump from 1 to 3 by
            // that changes the area by 2e-10. A slope that climbs by 2 changes as much, so no strip can do better
            var hidden = strip.Climb * Rounding.GapAt(strip.FurthestX);
            var isSettled = strip.Error <= hidden;
            var isNarrow = Math.Abs(strip.Right - strip.Left) < narrowest
                || strip.WidthOfX < Rounding.ShortestStep(strip.FurthestX);
            if (!isSettled && !isNarrow) return strip.Halve(PointAt);

            var isPeak = strip.IsPeakWithoutLimit(PointAt, from, to, allowedError);
            if (isNarrow && isPeak)
                throw new CalculationException(
                    $"The integral does not converge near {XAt((strip.Left + strip.Right) / 2)}, where f may grow " +
                    "without limit. Split the range at that point");

            if (!isSettled || isPeak) return strip.Halve(PointAt);

            rounding += hidden;
            return [strip with { Error = 0 }];
        }
    }

    private static List<Strip> CutEvenly(Func<double, Point> pointAt, double from, double to, int count)
    {
        // Lerp makes the last edge exactly the end. Past it f may have no value, as with root(1 - x) at 1
        double[] edges = [.. Enumerable.Range(0, count + 1).Select(i => double.Lerp(from, to, i / (double)count))];
        Point[] points = [.. edges.Select(pointAt)];

        return Enumerable.Range(0, count)
            .Select(i => Strip.Measure(pointAt, edges[i], edges[i + 1], points[i], points[i + 1]))
            .ToList();
    }

    /// <summary>x, f(x), and the height of the curve whose area is added up, which is f(x) * dx/dt.</summary>
    private readonly record struct Point(double X, double Value, double Height);

    private sealed record Strip(double Left, double Right, Point[] Points, double Area, double Error)
    {
        // where the 7 points are, from the middle to an edge at -1 or 1
        private static readonly double[] Places =
            [-1, -Math.Sqrt(2 / 3.0), -Math.Sqrt(1 / 5.0), 0, Math.Sqrt(1 / 5.0), Math.Sqrt(2 / 3.0), 1];

        // the places of a strip in one of its halves: -0.82 is -0.63 in the left half, which goes from -1 to 0
        private static readonly double[][] WeightsInHalf =
            [.. Places.Select(place => LagrangeWeights(2 * place - Math.Sign(place)))];

        /// <summary>How far f moves inside the strip.</summary>
        public double Climb
        {
            get
            {
                var (lowest, highest) = (double.PositiveInfinity, double.NegativeInfinity);
                foreach (var point in Points)
                {
                    (lowest, highest) = (Math.Min(lowest, point.Value), Math.Max(highest, point.Value));
                }

                return highest - lowest;
            }
        }

        public double WidthOfX => Math.Abs(Points[^1].X - Points[0].X);

        /// <summary>The size of the x furthest from 0, where the doubles of this strip are furthest apart.</summary>
        public double FurthestX => Math.Max(Math.Abs(Points[0].X), Math.Abs(Points[^1].X));

        /// <summary>Estimates the area from left to right. First and last are the points at these ends.</summary>
        public static Strip Measure(Func<double, Point> pointAt, double left, double right, Point first, Point last)
        {
            var middle = (left + right) / 2;
            var halfWidth = (right - left) / 2;
            Point At(double place) => pointAt(middle + place * halfWidth);

            Point[] points = [first, At(Places[1]), At(Places[2]), At(Places[3]), At(Places[4]), At(Places[5]), last];

            var ends = points[0].Height + points[6].Height;
            var outer = points[1].Height + points[5].Height;
            var inner = points[2].Height + points[4].Height;
            var center = points[3].Height;

            // Gauss chose the places of the points too, so that a few are exact for a polynomial of high degree. With
            // the ends among them (Gauss-Lobatto), 4 points are exact up to x^5. For x^2 from -1 to 1 they give
            // (1 + 5 * 1/5 + 5 * 1/5 + 1) / 6 = 2/3
            // Kronrod kept such points and added more in between, here 3, which makes all 7 exact up to x^9
            // the weights are from Gander and Gautschi, Adaptive quadrature - revisited (2000)
            var gauss = halfWidth * (1 / 6.0 * ends + 5 / 6.0 * inner);
            var kronrod = halfWidth
                * (11 / 210.0 * ends + 72 / 245.0 * outer + 125 / 294.0 * inner + 16 / 35.0 * center);

            // the true area is unknown, so take the distance between the two estimates as the error
            // on a smooth curve the 7 points are far closer than that, but not at a jump, so keep all of it, to be safe
            return new Strip(left, right, points, kronrod, Math.Abs(kronrod - gauss));
        }

        /// <summary>Whether f seems to be infinite inside this narrow strip, and not only to jump.</summary>
        public bool IsPeakWithoutLimit(Func<double, Point> pointAt, double from, double to, double allowedError)
        {
            // come closer on each side, from 16 widths away to 1. Before a jump nothing changes, and the points inside
            // are as high as one side or the other. 1 / |x| climbs all the way, and far more on the last bit
            var width = Right - Left;
            double HeightAt(double t) =>
                pointAt(Math.Clamp(t, Math.Min(from, to), Math.Max(from, to))).Height;

            var (left, right) = (HeightAt(Left - width), HeightAt(Right + width));
            var before = Math.Max(
                Math.Abs(left - HeightAt(Left - 16 * width)), Math.Abs(right - HeightAt(Right + 16 * width)));
            var inside = Math.Max(
                Math.Min(left, right) - Points.Min(point => point.Height),
                Points.Max(point => point.Height) - Math.Max(left, right));

            // one of the 7 points is within 1/9 of a width of the peak, so for 1 / root|x| this is at least
            // (3 - 1) / (1 - 1/4) = 2.7 times. For log|x|, which has an area, it is about 1
            return inside > 1.5 * before && inside * Math.Abs(width) > allowedError;
        }

        public Strip[] Halve(Func<double, Point> pointAt)
        {
            var middle = (Left + Right) / 2;
            var left = Measure(pointAt, Left, middle, Points[0], Points[3]);
            var right = Measure(pointAt, middle, Right, Points[3], Points[6]);

            // for a corner 0.249 or 0.700 of the way from the middle to an edge, the two estimates agree, though both
            // are wrong. But then the halves do not add up to the whole, so count that difference as an error too
            var change = Math.Abs(left.Area + right.Area - Area);

            // all of these weigh both sides of a middle alike, so they can agree for heights of 0, 0, 1, 1, 1, 2 and 2,
            // wherever between the points the two jumps are. But this strip has seen two more points of each half, at
            // uneven places, and the curve through the 7 points of the half has to pass through them
            var missedLeft = Math.Max(Missed(left, 1), Missed(left, 2));
            var missedRight = Math.Max(Missed(right, 4), Missed(right, 5));

            // points of a half are less than a quarter of its width apart, so a jump that lies elsewhere between two of
            // them moves the area by at most that times its height
            var quarter = Math.Abs(middle - Left) / 4;

            return
            [
                left with { Error = Math.Max(left.Error, Math.Max(change, quarter * missedLeft)) },
                right with { Error = Math.Max(right.Error, Math.Max(change, quarter * missedRight)) }
            ];
        }

        /// <summary>How far the curve through the points of a half is from point i of this strip.</summary>
        private double Missed(Strip half, int i)
        {
            var height = 0.0;
            for (var j = 0; j < Places.Length; j++) height += WeightsInHalf[i][j] * half.Points[j].Height;

            return Math.Abs(height - Points[i].Height);
        }

        /// <summary>
        /// The polynomial through the 7 points is a sum of their heights at any place, each times one of these.
        /// </summary>
        private static double[] LagrangeWeights(double place) =>
        [
            // 1 at its own point, and 0 at the others: (place - a) / (own - a) * (place - b) / (own - b) and so on
            .. Places.Select(own => Places.Where(other => other != own)
                .Aggregate(1.0, (product, other) => product * (place - other) / (own - other)))
        ];
    }
}

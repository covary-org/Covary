namespace Covary.Animate.Morphing;

/// <summary>
/// Points joined by straight lines, on which any place can be found by how far along it is: from 0 at the first point
/// to 1 at the last or, on a closed line, back at the first.
/// </summary>
internal sealed class MeasuredLine
{
    // enough places to compare two shapes, and to find where on a round one a corner should go
    private const int Samples = 64;

    private readonly IReadOnlyList<Point> _points;

    // how far along each point is, and the end
    private readonly double[] _fractions;

    public MeasuredLine(IReadOnlyList<Point> points, bool isClosed)
    {
        _points = points;
        IsClosed = isClosed;
        _fractions = new double[isClosed ? points.Count + 1 : points.Count];
        for (var i = 1; i < _fractions.Length; i++)
            _fractions[i] = _fractions[i - 1] + (points[i % points.Count] - points[i - 1]).Length;

        // all points can be in one place, as those of a circle that has not grown yet. Then they are spread evenly
        var (length, last) = (_fractions[^1], _fractions.Length - 1);
        for (var i = 1; i < last; i++) _fractions[i] = length > 0 ? _fractions[i] / length : (double)i / last;
        _fractions[^1] = 1;
    }

    /// <summary>Fractions at even distances around a closed line.</summary>
    public static double[] EvenPlaces { get; } =
        [.. Enumerable.Range(0, Samples).Select(k => (double)k / Samples)];

    public IReadOnlyList<Point> Points => _points;

    public bool IsClosed { get; }

    /// <summary>Twice the area inside a closed line, and below 0 if it goes round clockwise.</summary>
    public double Area
    {
        get
        {
            var area = 0.0;
            for (var i = 1; i < _points.Count - 1; i++)
                area += (_points[i] - _points[0]).Cross(_points[i + 1] - _points[0]).Z;

            return area;
        }
    }

    public MeasuredLine Reversed() => new([.. _points.Reverse()], IsClosed);

    /// <summary>How far along a point is.</summary>
    public double FractionOf(int point) => _fractions[point];

    /// <summary>The place a fraction of the way along. A closed line can be gone round more than once.</summary>
    public PlaceOnLine PlaceAt(double fraction)
    {
        if (IsClosed) fraction -= Math.Floor(fraction);

        var next = Array.BinarySearch(_fractions, fraction);
        if (next >= 0) return PlaceOnLine.At(next % _points.Count);
        next = Math.Clamp(~next, 1, _fractions.Length - 1);
        var (before, after) = (_fractions[next - 1], _fractions[next]);

        return new PlaceOnLine(next - 1, next % _points.Count, (fraction - before) / (after - before));
    }

    /// <summary>
    /// The points from one fraction to just before another, which can be past the start of a closed line. Each comes
    /// with how far it is along that part, from 0 to 1.
    /// </summary>
    public IReadOnlyList<(double Along, PlaceOnLine Place)> PointsBetween(double start, double end)
    {
        const double rounding = 1e-12;
        var points = new List<(double, PlaceOnLine)>();
        for (var round = 0; round <= (IsClosed ? 1 : 0); round++)
        {
            for (var i = 0; i < _points.Count; i++)
            {
                var along = (_fractions[i] + round - start) / (end - start);
                if (along >= -rounding && along < 1 - rounding) points.Add((Math.Max(0, along), PlaceOnLine.At(i)));
            }
        }

        return points;
    }

    /// <summary>
    /// The points at which a closed line takes a turn that one can see. A circle has none, however many sides it is
    /// drawn with.
    /// </summary>
    public IReadOnlyList<int> FindCorners(double smallestTurn)
    {
        // two points in one place have no direction between them
        int[] sides = [.. Enumerable.Range(0, _points.Count).Where(i => SideFrom(i) != (0, 0))];

        return
        [
            .. sides.Where((point, k) =>
            {
                var (arriving, leaving) = (SideFrom(sides[k == 0 ? ^1 : k - 1]), SideFrom(point));

                return Math.Abs(Math.Atan2(arriving.Cross(leaving).Z, arriving.Dot(leaving))) >= smallestTurn;
            }),
        ];
    }

    /// <summary>
    /// How far along another closed line the place is that belongs to the start of this one, so that places which are
    /// as far along from there are closest together.
    /// </summary>
    public double FindShift(MeasuredLine other)
    {
        var (mine, its) = (Centered(), other.Centered());

        // the squares of the distances add up to the least where the sum of the dot products is the largest
        return (double)Enumerable.Range(0, Samples).MaxBy(shift =>
        {
            var sum = 0.0;
            for (var k = 0; k < Samples; k++) sum += mine[k].Dot(its[(k + shift) % Samples]);

            return Math.Round(sum, 9); // the first of equal ones
        }) / Samples;
    }

    /// <summary>How far it is to places on another line that are as far along, by the sum of the squares.</summary>
    public double DistanceTo(MeasuredLine other) =>
        Sample().Zip(other.Sample(), (a, b) => (b - a).Dot(b - a)).Sum();

    /// <summary>Some places on it, as if it were around (0, 0) and as large as any other.</summary>
    public Point[] Normalize(IEnumerable<double> fractions)
    {
        var samples = Sample();
        var middle = MiddleOf(samples);
        var size = Math.Sqrt(samples.Average(point => (point - middle).Dot(point - middle)));

        return [.. fractions.Select(at => (PlaceAt(at).On(_points) - middle) / (size > 0 ? size : 1))];
    }

    private Point[] Centered()
    {
        var samples = Sample();
        var middle = MiddleOf(samples);

        return [.. samples.Select(point => point - middle)];
    }

    // up to the end, or to just before the start of a closed line
    private Point[] Sample() =>
    [
        .. Enumerable.Range(0, Samples)
            .Select(k => PlaceAt((double)k / (IsClosed ? Samples : Samples - 1)).On(_points)),
    ];

    private Point SideFrom(int point) => _points[(point + 1) % _points.Count] - _points[point];

    private static Point MiddleOf(Point[] points) => points.Aggregate((a, b) => a + b) / points.Length;
}

/// <summary>
/// A place on a line, as a part of the way from one of its points to another. So it is still a place on the line if
/// that has changed its shape, as long as it has as many points.
/// </summary>
internal readonly record struct PlaceOnLine(int From, int To, double Fraction)
{
    public static PlaceOnLine At(int point) => new(point, point, 0);

    public Point On(IReadOnlyList<Point> points) =>
        Fraction == 0 ? points[From] : Point.Lerp(points[From], points[To], Fraction);

    /// <summary>The same place if the points were in the opposite order.</summary>
    public PlaceOnLine Reversed(int last) => new(last - From, last - To, Fraction);
}

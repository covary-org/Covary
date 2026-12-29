namespace Covary.Animate.Morphing;

/// <summary>
/// Which place on one line goes to which place on another while the first turns into the second. Both are closed, or
/// both have two ends. It holds as long as they keep their number of points, however those move.
/// </summary>
/// <remarks>
/// Every point of either line is in a pair, so at the start and at the end the lines are exactly themselves. Corners go
/// to corners where they can. Between two of those, equal parts of the one line go to equal parts of the other.
/// </remarks>
internal sealed class Correspondence
{
    // a circle is drawn with turns of 1.4 degrees, and a polygon with 18 corners still has turns of 20
    private const double SmallestTurn = Math.PI / 10;

    // two shapes with less in common than this are not turned into each other's direction, as there is none
    private const double LeastLikeness = 0.8;

    // two ends are one if they are closer than this part of the way of the middle. Arrows from a dot to two others
    // start at different points of its edge
    private const double MostOfPivot = 0.25;

    private const double Rounding = 1e-9;

    private readonly PlacePair[] _pairs;

    // how far the second is turned against the first, in radians, and what it turns about. Null is the middle
    private readonly double _rotation;
    private readonly PlacePair? _pivot;

    // how many pairs the start of the line moves on the way, for one with dashes, which are counted from there
    private readonly int _slide;

    private Correspondence(MeasuredLine from, MeasuredLine to, PlacePair[] pairs, int slide)
    {
        _pairs = pairs;
        _slide = slide;

        // the graph of a function goes up and down, and is not turned to a steeper one. The ends of a straight line go
        // straight as well, unless it would become much shorter by that
        var areStraight = !from.IsClosed && from.Points.Count == 2 && to.Points.Count == 2;
        var rotation = from.IsClosed || areStraight ? FindRotation(from.Points, to.Points) : 0;
        _rotation = areStraight && Math.Abs(rotation) <= Math.PI / 2 ? 0 : rotation;
        _pivot = areStraight ? FindPivot(from.Points, to.Points) : null;
    }

    /// <summary>The one on which the points have the shortest way.</summary>
    /// <param name="from">The first line.</param>
    /// <param name="to">The second line, which is closed if the first is.</param>
    /// <param name="fromIsOrdered">
    /// Whether one sees in which direction the first is drawn, as with dashes or an arrowhead.
    /// </param>
    /// <param name="toIsOrdered">The same for the second.</param>
    public static Correspondence Between(
        MeasuredLine from, MeasuredLine to, bool fromIsOrdered = false, bool toIsOrdered = false)
    {
        // two closed lines go round in the same direction, or one would turn over
        var isReversed = from.IsClosed
            ? from.Area * to.Area < 0
            : !(fromIsOrdered && toIsOrdered) && from.DistanceTo(to.Reversed()) < from.DistanceTo(to) - Rounding;
        var second = isReversed ? to.Reversed() : to;

        PlacePair[] pairs = [.. from.IsClosed ? PairClosed(from, second) : PairOpen(from, second)];
        if (isReversed)
        {
            var last = to.Points.Count - 1;
            pairs = [.. pairs.Select(pair => new PlacePair(pair.First, pair.Second.Reversed(last)))];
        }

        // the line is drawn in the direction and from the start of the one where that can be seen
        if (isReversed && toIsOrdered && !fromIsOrdered) Array.Reverse(pairs);
        if (!from.IsClosed) return new Correspondence(from, to, pairs, slide: 0);

        var start = Array.FindIndex(pairs, pair => pair.First == PlaceOnLine.At(0));
        var target = Array.FindIndex(pairs, pair => pair.Second == PlaceOnLine.At(0));
        if (toIsOrdered && !fromIsOrdered) start = target;
        var ahead = (target - start + pairs.Length) % pairs.Length;
        var slide = !fromIsOrdered || !toIsOrdered ? 0 : ahead <= pairs.Length / 2 ? ahead : ahead - pairs.Length;

        return new Correspondence(from, to, [.. pairs[start..], .. pairs[..start]], slide);
    }

    /// <summary>The line that is a fraction of the way from the first to the second.</summary>
    /// <param name="from">The first line, as it is now.</param>
    /// <param name="to">The second line, as it is now.</param>
    /// <param name="fraction">0 gives the first, and 1 the second.</param>
    /// <param name="turn">How much further than before the second is turned against the first, in radians.</param>
    public Point[] At(IReadOnlyList<Point> from, IReadOnlyList<Point> to, double fraction, double turn = 0)
    {
        var rotation = _rotation + turn;
        var points = rotation == 0
            ? [.. _pairs.Select(pair => Point.Lerp(pair.First.On(from), pair.Second.On(to), fraction))]
            : TurnAndMove(from, to, fraction, rotation);

        return _slide == 0 ? points : StartAt(points, fraction * _slide);
    }

    /// <summary>
    /// The same with a rotation on the way. In a straight line, all points would come closer to each other meanwhile,
    /// and for half a turn they would meet in one.
    /// </summary>
    private Point[] TurnAndMove(
        IReadOnlyList<Point> from, IReadOnlyList<Point> to, double fraction, double rotation)
    {
        var (first, second) = _pivot is { } still
            ? (still.First.On(from), still.Second.On(to))
            : (MiddleOf(from, isFirst: true), MiddleOf(to, isFirst: false));
        var pivot = Point.Lerp(first, second, fraction);

        return
        [
            .. _pairs.Select(pair =>
            {
                var (a, b) = (pair.First.On(from) - first, pair.Second.On(to) - second);

                return pivot + Point.Lerp(a, b.Rotated(-rotation), fraction).Rotated(fraction * rotation);
            }),
        ];
    }

    /// <summary>Pairs the points of two lines with two ends.</summary>
    private static IEnumerable<PlacePair> PairOpen(MeasuredLine from, MeasuredLine to)
    {
        // a graph with as many points as another is most likely that of another function at the same places
        if (from.Points.Count == to.Points.Count)
            return from.Points.Select((_, k) => new PlacePair(PlaceOnLine.At(k), PlaceOnLine.At(k)));

        var ends = new PlacePair(PlaceOnLine.At(from.Points.Count - 1), PlaceOnLine.At(to.Points.Count - 1));

        return PairSection(from, to, (0, 1), (0, 1)).Append(ends);
    }

    private static IEnumerable<PlacePair> PairClosed(MeasuredLine from, MeasuredLine to)
    {
        var anchors = FindAnchors(from, to);

        return anchors.SelectMany((anchor, k) =>
        {
            var next = anchors[(k + 1) % anchors.Length];

            return PairSection(
                from, to, (anchor.From, After(anchor.From, next.From)), (anchor.To, After(anchor.To, next.To)));
        });

        // the next one can be past the start of the line, and is the same one if there is no other
        static double After(double before, double next) => next > before ? next : next + 1;
    }

    /// <summary>
    /// Pairs the points of both lines from one place to another, but without the last. Those of the one that have no
    /// partner get the place on the other that is as far along.
    /// </summary>
    private static IEnumerable<PlacePair> PairSection(
        MeasuredLine from, MeasuredLine to, (double Start, double End) mine, (double Start, double End) its)
    {
        var (first, second) = (from.PointsBetween(mine.Start, mine.End), to.PointsBetween(its.Start, its.End));
        for (var (i, k) = (0, 0); i < first.Count || k < second.Count;)
        {
            var (a, b) = (AlongAt(first, i), AlongAt(second, k));
            if (Math.Abs(a - b) <= Rounding)
                yield return new PlacePair(first[i++].Place, second[k++].Place);
            else if (a < b)
                yield return new PlacePair(first[i++].Place, to.PlaceAt(double.Lerp(its.Start, its.End, a)));
            else
                yield return new PlacePair(from.PlaceAt(double.Lerp(mine.Start, mine.End, b)), second[k++].Place);
        }

        static double AlongAt(IReadOnlyList<(double Along, PlaceOnLine Place)> points, int k) =>
            k < points.Count ? points[k].Along : double.PositiveInfinity;
    }

    /// <summary>
    /// The pairs that the others are counted from, as fractions along two closed lines: each corner of the one with
    /// fewer of them, and the corner that it goes to or, if the other is round, the place there.
    /// </summary>
    private static (double From, double To)[] FindAnchors(MeasuredLine from, MeasuredLine to)
    {
        var (mine, its) = (CornersOf(from), CornersOf(to));
        if (mine.Length == 0 && its.Length == 0) return [(0, from.FindShift(to))];

        // the corners that all have a partner, and those that may stay without one
        var isSwapped = mine.Length == 0 || (its.Length > 0 && its.Length < mine.Length);
        var (few, many) = isSwapped ? (to, from) : (from, to);
        var (corners, candidates) = isSwapped ? (its, mine) : (mine, its);
        if (candidates.Length == 0) candidates = MeasuredLine.EvenPlaces;

        var partners = CornerMatch.Find(few.Normalize(corners), many.Normalize(candidates));

        return
        [
            .. corners.Zip(partners, (corner, partner) => isSwapped
                ? (candidates[partner], corner)
                : (corner, candidates[partner])),
        ];

        static double[] CornersOf(MeasuredLine line)
        {
            var corners = line.FindCorners(SmallestTurn);

            return corners.Count <= CornerMatch.MostCorners ? [.. corners.Select(line.FractionOf)] : [];
        }
    }

    /// <summary>A closed line that starts somewhere else, by a number of points from its start.</summary>
    private static Point[] StartAt(Point[] points, double number)
    {
        var whole = (int)Math.Floor(number);
        var start = (whole % points.Length + points.Length) % points.Length;
        var first = Point.Lerp(points[start], points[(start + 1) % points.Length], number - whole);

        return [first, .. points[(start + 1)..], .. points[..(start + 1)]];
    }

    /// <summary>
    /// The end that two straight lines share, or nearly so. One that turns into the other turns about that. Null if
    /// there is none.
    /// </summary>
    private PlacePair? FindPivot(IReadOnlyList<Point> from, IReadOnlyList<Point> to)
    {
        var closest = _pairs.MinBy(WayOf);
        var wayOfMiddle = (MiddleOf(to, isFirst: false) - MiddleOf(from, isFirst: true)).Length;

        return WayOf(closest) < MostOfPivot * wayOfMiddle ? closest : null;

        double WayOf(PlacePair pair) => (pair.Second.On(to) - pair.First.On(from)).Length;
    }

    /// <summary>
    /// The rotation that brings the first closest to the second. With the points of both around (0, 0), its tangent is
    /// the sum of their cross products over that of their dot products.
    /// </summary>
    private double FindRotation(IReadOnlyList<Point> from, IReadOnlyList<Point> to)
    {
        var (first, second) = (MiddleOf(from, isFirst: true), MiddleOf(to, isFirst: false));
        var fit = RotationFit.Of(
            [.. _pairs.Select(pair => pair.First.On(from) - first)],
            [.. _pairs.Select(pair => pair.Second.On(to) - second)]);

        return fit.Likeness >= LeastLikeness ? fit.Angle : 0;
    }

    private Point MiddleOf(IReadOnlyList<Point> points, bool isFirst)
    {
        Point sum = (0, 0);
        foreach (var pair in _pairs) sum += (isFirst ? pair.First : pair.Second).On(points);

        return sum / _pairs.Length;
    }
}

/// <summary>A place on one line, and the place on another that it goes to.</summary>
internal readonly record struct PlacePair(PlaceOnLine First, PlaceOnLine Second);

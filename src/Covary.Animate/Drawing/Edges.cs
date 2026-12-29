using Covary.Animate.Geometry;

namespace Covary.Animate.Drawing;

/// <summary>
/// The four edges of axes, at which whatever is on them is cut off. It happens before a pen draws anything, so a line
/// that comes in begins where one sees it.
/// </summary>
/// <param name="width">From the left edge to the right.</param>
/// <param name="height">From the lower edge to the upper.</param>
/// <param name="toScene">Takes the axes, where (0, 0) is the middle of the four edges, to the scene.</param>
internal sealed class Edges(double width, double height, Similarity toScene)
{
    // a line along an edge is on it and stays, also if rounding has put it just outside
    private const double Tolerance = 1e-9;

    private readonly Similarity _toAxes = toScene.Inverse;
    private readonly double _right = width / 2;
    private readonly double _top = height / 2;

    /// <summary>
    /// What is left of a piece on the scene. If that is nothing, it is the whole piece with an opacity of 0, so that it
    /// still has a place for whatever goes by it.
    /// </summary>
    public IReadOnlyList<Piece> Cut(Piece piece)
    {
        // most things are inside, and stay exactly as they are
        IReadOnlyList<Point> decisive = piece is Disc spot ? [spot.Center] : piece.Extent;
        if (piece is Silhouette || decisive.All(point => IsInside(_toAxes.Map(point)))) return [piece];

        var own = piece.Map(_toAxes);
        IReadOnlyList<Piece> left = own switch
        {
            Line line => CutLine(line),
            Area area => CutArea(area),
            Disc disc => [disc.Faded(PartOf(disc))],
            _ => throw new NotSupportedException($"A {piece.GetType().Name} cannot be cut at an edge"),
        };

        return left.Count > 0 ? [.. left.Select(it => it.Map(toScene))] : [piece.Faded(0)];
    }

    /// <summary>The parts of a line that are inside. A head stays with the end that it is on.</summary>
    private Line[] CutLine(Line line)
    {
        var parts = FindPartsInside(line.Points);

        return
        [
            .. parts.Select(part => line with
            {
                Points = part.Points,
                HeadSize = part.HasEnd ? line.HeadSize : 0,
            }),
        ];
    }

    /// <summary>The inside is cut as a whole, and the line around it only where there is one.</summary>
    private Piece[] CutArea(Area area)
    {
        var pieces = new List<Piece>();
        if (area.Fill is not null && CutPolygon(area.Corners) is { Count: > 2 } corners)
            pieces.Add(area with { Corners = corners, Outline = null, IsInsideLine = area.Outline is not null });

        if (area.Outline is { } outline)
        {
            var parts = FindPartsInside(area.ClosedLine);

            // the first corner is no end, so what begins there goes on from what ends there
            if (parts is [{ HasStart: true } first, .., { HasEnd: true } last])
                parts = [.. parts[1..^1], last with { Points = [.. last.Points, .. first.Points.Skip(1)] }];

            pieces.AddRange(parts.Select(part => new Line(part.Points, outline)
            {
                Opacity = area.Opacity,
                Family = area.Family,
                IsAroundFill = area.Fill is not null,
            }));
        }

        return [.. pieces];
    }

    /// <summary>
    /// How much one sees of a spot whose middle is outside. Until then it is whole, as half a dot would look like a
    /// mistake, and from there on it fades until none of it reaches the edge any more.
    /// </summary>
    private double PartOf(Disc disc)
    {
        var outside = double.Hypot(
            Math.Max(0, Math.Abs(disc.Center.X) - _right),
            Math.Max(0, Math.Abs(disc.Center.Y) - _top));

        return Math.Max(0, 1 - outside / disc.Radius);
    }

    private bool IsInside(Point point) =>
        Math.Abs(point.X) <= _right + Tolerance && Math.Abs(point.Y) <= _top + Tolerance;

    private Part[] FindPartsInside(IReadOnlyList<Point> line)
    {
        var parts = new List<Part>();
        Part? open = null;
        for (var i = 1; i < line.Count; i++)
        {
            var (from, to) = (line[i - 1], line[i]);
            if (FindInside(from, to) is not var (enters, leaves))
            {
                open = null;
                continue;
            }

            if (open is null || enters > 0)
            {
                open = new Part([Point.Lerp(from, to, enters)], HasStart: i == 1 && enters == 0, HasEnd: false);
                parts.Add(open);
            }

            open.Points.Add(Point.Lerp(from, to, leaves));
            if (leaves < 1) open = null;
        }

        // the last one still goes on if the line ends inside
        if (open is not null) parts[^1] = open with { HasEnd = true };

        // one that only touches an edge has no length
        return [.. parts.Where(part => part.Points.Any(point => point != part.Points[0]))];
    }

    /// <summary>
    /// The part of a straight line that is inside, as two fractions of it, by Liang and Barsky: at each of the four
    /// edges it either comes in, which moves the start on, or goes out, which moves the end back.
    /// </summary>
    private (double Enters, double Leaves)? FindInside(Point from, Point to)
    {
        var (enters, leaves) = (0.0, 1.0);
        ReadOnlySpan<(double Room, double Way)> edges =
        [
            (_right - from.X, to.X - from.X),
            (_right + from.X, from.X - to.X),
            (_top - from.Y, to.Y - from.Y),
            (_top + from.Y, from.Y - to.Y),
        ];

        foreach (var (room, way) in edges)
        {
            if (Math.Max(-room, way - room) <= Tolerance) continue; // both ends are on this side

            if (way > 0) leaves = Math.Min(leaves, room / way);
            else if (way < 0) enters = Math.Max(enters, room / way);
            else return null;
        }

        return enters < leaves ? (enters, leaves) : null;
    }

    /// <summary>
    /// The inside of a polygon that is also inside of the edges, by Sutherland and Hodgman: cut along one edge after
    /// the other. Where it comes apart, its parts stay joined by a line along an edge, which has nothing in it.
    /// </summary>
    private List<Point> CutPolygon(IReadOnlyList<Point> corners)
    {
        List<Point> left = [.. corners];
        left = CutAlong(left, point => _right - point.X);
        left = CutAlong(left, point => _right + point.X);
        left = CutAlong(left, point => _top - point.Y);
        left = CutAlong(left, point => _top + point.Y);

        return left;

        static List<Point> CutAlong(List<Point> corners, Func<Point, double> room)
        {
            var left = new List<Point>();
            for (var i = 0; i < corners.Count; i++)
            {
                var (from, to) = (corners[i == 0 ? ^1 : i - 1], corners[i]);
                var (before, after) = (room(from), room(to));
                if (before >= 0 != after >= 0) left.Add(Point.Lerp(from, to, before / (before - after)));
                if (after >= 0) left.Add(to);
            }

            return left;
        }
    }

    /// <summary>A part of a line, and whether it has the two ends of that.</summary>
    private sealed record Part(List<Point> Points, bool HasStart, bool HasEnd);
}

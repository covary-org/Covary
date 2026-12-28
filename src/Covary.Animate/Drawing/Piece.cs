using Covary.Animate.Geometry;

namespace Covary.Animate.Drawing;

/// <summary>
/// A part of a picture, as plain data. Points are in units of the scene, or in those of the thing before it is put
/// there. Line widths are in 1080ths of the picture's height.
/// </summary>
internal abstract record Piece
{
    /// <summary>From 0 to 1, for the piece as a whole and on top of what its colours have.</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Points on its outer edge, enough to find the box around it. The width of lines is left out.</summary>
    public abstract IReadOnlyList<Point> Extent { get; }

    /// <summary>The same piece somewhere else. Lines keep their width, and are bent if the mapping does that.</summary>
    public Piece Map(Mapping mapping)
    {
        var piece = double.IsFinite(mapping.LongestStep) ? Refine(mapping.LongestStep) : this;

        return piece.Map(mapping.Map, mapping.Scale);
    }

    /// <param name="map">Takes each point to its new place.</param>
    /// <param name="scale">How many times larger a disc becomes. It stays round, whatever the map does.</param>
    protected abstract Piece Map(Func<Point, Point> map, double scale);

    /// <summary>The same with enough points for a map that bends it. Something round needs no more.</summary>
    protected virtual Piece Refine(double longestStep) => this;
}

/// <summary>A line through points, perhaps with an arrowhead at the last one.</summary>
internal sealed record Line(IReadOnlyList<Point> Points, Stroke Stroke, bool HasHead = false) : Piece
{
    public override IReadOnlyList<Point> Extent => Points;

    protected override Piece Map(Func<Point, Point> map, double scale) =>
        this with { Points = [.. Points.Select(map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Points = Polyline.Refine(Points, longestStep) };
}

/// <summary>The inside of a closed line, the line itself, or both. The last corner is joined to the first.</summary>
internal sealed record Area(IReadOnlyList<Point> Corners, SceneColor? Fill, Stroke? Outline) : Piece
{
    public override IReadOnlyList<Point> Extent => Corners;

    /// <summary>The line around it, which ends where it began.</summary>
    public IReadOnlyList<Point> ClosedLine => [.. Corners, Corners[0]];

    protected override Piece Map(Func<Point, Point> map, double scale) =>
        this with { Corners = [.. Corners.Select(map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Corners = [.. Polyline.Refine(ClosedLine, longestStep).SkipLast(1)] };
}

/// <summary>A round spot.</summary>
internal sealed record Disc(Point Center, double Radius, SceneColor Color) : Piece
{
    public override IReadOnlyList<Point> Extent => [Center - (Radius, Radius), Center + (Radius, Radius)];

    protected override Piece Map(Func<Point, Point> map, double scale) =>
        this with { Center = map(Center), Radius = scale * Radius };
}

/// <summary>How a line is drawn. The width is in 1080ths of the picture's height.</summary>
internal readonly record struct Stroke(SceneColor Color, double Width, bool IsDashed = false);

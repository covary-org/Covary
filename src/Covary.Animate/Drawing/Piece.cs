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

        return piece.Put(mapping);
    }

    /// <summary>The same piece somewhere else, once it has enough points for it.</summary>
    protected abstract Piece Put(Mapping mapping);

    /// <summary>The same with enough points for a map that bends it. What keeps its shape needs no more.</summary>
    protected virtual Piece Refine(double longestStep) => this;
}

/// <summary>A line through points, perhaps with an arrowhead at the last one.</summary>
internal sealed record Line(IReadOnlyList<Point> Points, Stroke Stroke, bool HasHead = false) : Piece
{
    public override IReadOnlyList<Point> Extent => Points;

    protected override Piece Put(Mapping mapping) =>
        this with { Points = [.. Points.Select(mapping.Map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Points = Polyline.Refine(Points, longestStep) };
}

/// <summary>The inside of a closed line, the line itself, or both. The last corner is joined to the first.</summary>
internal sealed record Area(IReadOnlyList<Point> Corners, SceneColor? Fill, Stroke? Outline) : Piece
{
    public override IReadOnlyList<Point> Extent => Corners;

    /// <summary>The line around it, which ends where it began.</summary>
    public IReadOnlyList<Point> ClosedLine => [.. Corners, Corners[0]];

    protected override Piece Put(Mapping mapping) =>
        this with { Corners = [.. Corners.Select(mapping.Map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Corners = [.. Polyline.Refine(ClosedLine, longestStep).SkipLast(1)] };
}

/// <summary>A round spot. It stays round, whatever the mapping does.</summary>
internal sealed record Disc(Point Center, double Radius, SceneColor Color) : Piece
{
    public override IReadOnlyList<Point> Extent => [Center - (Radius, Radius), Center + (Radius, Radius)];

    protected override Piece Put(Mapping mapping) =>
        this with { Center = mapping.Map(Center), Radius = mapping.Scale * Radius };
}

/// <summary>
/// Filled shapes with curves and holes that belong together, such as the letters of a text. They keep their shape,
/// whatever the mapping does to the points around them.
/// </summary>
/// <param name="Parts">In the order in which a pen draws them, and in coordinates of their own.</param>
/// <param name="Box">The room that they take there. Some may stick out of it, and some may leave a part empty.</param>
/// <param name="Place">Takes those coordinates to where the rest of the picture is.</param>
/// <param name="Color">The colour of all of them.</param>
internal sealed record Silhouette(IReadOnlyList<Outline> Parts, Box Box, Similarity Place, SceneColor Color) : Piece
{
    /// <summary>What it says, for somebody who cannot see it, or null if it says nothing.</summary>
    public string? Words { get; init; }

    public override IReadOnlyList<Point> Extent => [.. Box.Corners.Select(Place.Map)];

    protected override Piece Put(Mapping mapping) => this with { Place = mapping.Map(Place) };
}

/// <summary>How a line is drawn. The width is in 1080ths of the picture's height.</summary>
internal readonly record struct Stroke(SceneColor Color, double Width, bool IsDashed = false);

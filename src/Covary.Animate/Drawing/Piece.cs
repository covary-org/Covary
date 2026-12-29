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

    /// <summary>
    /// For something with several kinds of pieces, such as the lines of a grid that go up and those that go across. One
    /// kind only turns into the same kind if there is one.
    /// </summary>
    public int Family { get; init; }

    /// <summary>
    /// Whether it is in front of everything that is on the thing it belongs to, such as the number of an axis that a
    /// graph runs through. Otherwise it is behind that.
    /// </summary>
    public bool IsInFront { get; init; }

    /// <summary>
    /// How far its points have been turned already, in radians. Only what turns it into something else has to
    /// know, as a whole turn looks like none.
    /// </summary>
    public double Angle { get; init; }

    /// <summary>Points on its outer edge, enough to find the box around it. The width of lines is left out.</summary>
    public abstract IReadOnlyList<Point> Extent { get; }

    /// <summary>What makes it look as it does, apart from its opacity and its points.</summary>
    protected abstract object Look { get; }

    /// <summary>Whether it looks the same as another one, but for rounding.</summary>
    public bool LooksLike(Piece other) =>
        Look.Equals(other.Look) && Math.Abs(Opacity - other.Opacity) < Easing.Tolerance
        && Extent.Count == other.Extent.Count && Extent.Zip(other.Extent).All(it => it.First.IsNear(it.Second));

    /// <summary>The same piece with a part of its opacity. One outside of 0 to 1 counts as the end.</summary>
    public Piece Faded(double part) => this with { Opacity = Opacity * Math.Clamp(part, 0, 1) };

    /// <summary>The same piece with another opacity for each colour in it, worked out from the one it has.</summary>
    public abstract Piece WithOpacities(Func<double, double> change);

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
/// <param name="Points">Joined in order.</param>
/// <param name="Stroke">How it is drawn.</param>
/// <param name="HeadSize">1 for an arrow, 0 for a line without a head, and between them while one becomes the other.
/// </param>
internal sealed record Line(IReadOnlyList<Point> Points, Stroke Stroke, double HeadSize = 0) : Piece
{
    /// <summary>
    /// Whether it belongs to the inside of a shape that has been cut off at an edge, which is a piece of its own.
    /// </summary>
    public bool IsAroundFill { get; init; }

    public override IReadOnlyList<Point> Extent => Points;

    protected override object Look => (Stroke, HeadSize);

    public override Piece WithOpacities(Func<double, double> change) =>
        this with { Stroke = Stroke.WithOpacity(change) };

    protected override Piece Put(Mapping mapping) =>
        this with { Points = [.. Points.Select(mapping.Map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Points = Polyline.Refine(Points, longestStep) };
}

/// <summary>The inside of a closed line, the line itself, or both. The last corner is joined to the first.</summary>
internal sealed record Area(IReadOnlyList<Point> Corners, SceneColor? Fill, Stroke? Outline) : Piece
{
    /// <summary>
    /// Whether it is the inside of a shape that has been cut off at an edge, whose line is in pieces of its own.
    /// </summary>
    public bool IsInsideLine { get; init; }

    public override IReadOnlyList<Point> Extent => Corners;

    protected override object Look => (Fill, Outline);

    /// <summary>The line around it, which ends where it began.</summary>
    public IReadOnlyList<Point> ClosedLine => [.. Corners, Corners[0]];

    public override Piece WithOpacities(Func<double, double> change) =>
        this with { Fill = Fill?.WithOpacity(change), Outline = Outline?.WithOpacity(change) };

    protected override Piece Put(Mapping mapping) =>
        this with { Corners = [.. Corners.Select(mapping.Map)] };

    protected override Piece Refine(double longestStep) =>
        this with { Corners = [.. Polyline.Refine(ClosedLine, longestStep).SkipLast(1)] };
}

/// <summary>A round spot. It stays round, whatever the mapping does.</summary>
internal sealed record Disc(Point Center, double Radius, SceneColor Color) : Piece
{
    public override IReadOnlyList<Point> Extent => [Center - (Radius, Radius), Center + (Radius, Radius)];

    protected override object Look => Color;

    public override Piece WithOpacities(Func<double, double> change) =>
        this with { Color = Color.WithOpacity(change) };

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
    /// <summary>The number of the word that each part belongs to.</summary>
    public required IReadOnlyList<int> WordOf { get; init; }

    /// <summary>
    /// Where its parts are in a whole text, if that is drawn as several of these. Null if this is all of it.
    /// </summary>
    public LettersInWhole? InWhole { get; init; }

    /// <summary>What it says, for somebody who cannot see it, or null if it says nothing.</summary>
    public string? Words { get; init; }

    public override IReadOnlyList<Point> Extent => [.. Box.Corners.Select(Place.Map)];

    // the same letter has the same lines wherever it is
    protected override object Look => (Color, Words, Parts.Count > 0 ? Parts[0].Lines : null);

    /// <summary>One of its parts alone, with a box around only that.</summary>
    public Silhouette OnlyPart(int number) => this with
    {
        Parts = [Parts[number]],
        WordOf = [WordOf[number]],
        Box = Box.Around([.. Parts[number].ToPolylines(stepsPerCurve: 1).SelectMany(line => line)]),
        InWhole = null,
        Words = null,
    };

    /// <summary>Some of its parts. The room that it takes stays as it is.</summary>
    public Silhouette Only(IReadOnlyList<int> numbers) => this with
    {
        Parts = [.. numbers.Select(k => Parts[k])],
        WordOf = [.. numbers.Select(k => WordOf[k])],
        InWhole = null,
        Words = null,
    };

    public override Piece WithOpacities(Func<double, double> change) =>
        this with { Color = Color.WithOpacity(change) };

    protected override Piece Put(Mapping mapping) => this with { Place = mapping.Map(Place) };
}

/// <summary>
/// Some letters of a text, from which others have been taken out. They are still drawn, and read, in the order of the
/// whole.
/// </summary>
/// <param name="Whole">The same object for all that belong together.</param>
/// <param name="Numbers">The number of each letter in the whole, counted from 0.</param>
/// <param name="Count">How many letters the whole has.</param>
internal sealed record LettersInWhole(object Whole, IReadOnlyList<int> Numbers, int Count);

/// <summary>How a line is drawn.</summary>
/// <param name="Color">The colour.</param>
/// <param name="Width">In 1080ths of the picture's height.</param>
/// <param name="Gaps">How far the gaps between dashes are open: 1 for a dashed line, and 0 for a full one.</param>
internal readonly record struct Stroke(SceneColor Color, double Width, double Gaps = 0)
{
    // for a line of width 1, so that a thick one is seen to be dashed as well
    private const double DashPerWidth = 3.5;
    private const double GapPerWidth = 2.5;

    /// <summary>How long each dash is, if there are gaps. In the same unit as the width.</summary>
    public double DashLength => DashPerWidth * Width;

    /// <summary>How long the gap after each dash is. In the same unit as the width.</summary>
    public double GapLength => Gaps * GapPerWidth * Width;

    public Stroke WithOpacity(Func<double, double> change) => this with { Color = Color.WithOpacity(change) };
}

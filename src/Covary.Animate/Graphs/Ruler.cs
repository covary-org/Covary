using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Plots.Layout.Axes;

namespace Covary.Animate.Graphs;

/// <summary>
/// One of two axes: its line, its marks with their numbers, and its label. Everything is in units of the scene, with
/// (0, 0) in the middle of the four edges of both.
/// </summary>
/// <param name="Limits">The values at its two ends.</param>
/// <param name="Length">From one end to the other.</param>
/// <param name="Level">How far it is above the middle or, for the y axis, to the right of it.</param>
/// <param name="IsVertical">Whether it is the y axis.</param>
/// <param name="PartCrossed">
/// 1 if the other axis goes on past it, so that a number there would be on a line, and 0 if not. It is between them on
/// the way from one to the other.
/// </param>
/// <param name="Theme">Says how large words and lines are.</param>
internal sealed record Ruler(
    Limits Limits, double Length, double Level, bool IsVertical, double PartCrossed, Theme Theme)
{
    // the axes are there to help, so they are quieter than what is on them
    private const double LinePerLineWidth = 0.6;
    private const double NumberPerTextSize = 0.68;
    private const double LabelPerTextSize = 0.8;

    // in units of the scene
    private const double MarkLength = 0.1;
    private const double Gap = 0.06;
    private const double LabelGap = 0.22;

    // numbers closer than this look like one, and closer above each other than this part of their height too
    private const double SmallestGap = 0.3;
    private const double SmallestLineHeight = 1.3;

    // of the line around the plate behind a number, in 1080ths of the picture's height. Half of it sticks out
    private const double PlateLineWidth = 12;

    // a capital letter and a digit are that high in a line of 1
    private const double DigitPerLine = 0.6;

    // every second number, or fifth, can still be counted on from in the head
    private static readonly int[] Steps = [1, 2, 5, 10, 20];

    private double NumberSize => NumberPerTextSize * Theme.TextSize;

    private double LabelSize => LabelPerTextSize * Theme.TextSize;

    // the lines of one axis turn into lines of the same one, and so do its numbers
    private int LineFamily => IsVertical ? 1 : 2;

    private int NumberFamily => IsVertical ? 3 : 4;

    private int PlateFamily => IsVertical ? 5 : 6;

    /// <summary>The line from end to end.</summary>
    public Piece Line => LineBetween(PointAt(0, 0), PointAt(1, 0));

    /// <summary>A short line at each mark, on the side of the numbers.</summary>
    public IEnumerable<Piece> Marks() => Limits.FindMarks((_, _) => 1).Select(it => LineBetween(
        PointAt(Limits.FractionOf(it.Tick.Value), 0),
        PointAt(Limits.FractionOf(it.Tick.Value), -MarkLength)).Faded(it.Opacity));

    /// <summary>
    /// A number at each mark, below the line or to the left of it. If they are too close to each other, some are left
    /// out, and so is the one where the axes cross. If a graph can run through them, they are in front of it, and each
    /// is on a plate.
    /// </summary>
    public IEnumerable<Piece> Numbers() => Limits.FindMarks(FindStep)
        .Select(it => (it.Tick, Opacity: it.Opacity * (1 - PartCrossed * PartAtCrossing(it.Tick))))
        .Where(it => it.Opacity > 0)
        .SelectMany(it => (PartCrossed > 0 ? PutInFront(NumberAt(it.Tick)) : [NumberAt(it.Tick)])
            .Select(piece => piece.Faded(it.Opacity)));

    /// <summary>A name at 0, 1, 2 and so on, below a line that is that far from the middle.</summary>
    public IEnumerable<Piece> Names(IReadOnlyList<string> names, double level) => names.Index()
        .Where(it => it.Index >= Limits.Min && it.Index <= Limits.Max)
        .Select(it => Write(
            it.Item, (PointAt(Limits.FractionOf(it.Index), 0).X, level - Gap), NumberSize, Side.Above, NumberFamily));

    /// <summary>
    /// What the axis is about: above the y axis, and to the right of the x axis or, if that is at the lower edge,
    /// centered below its numbers. It fades over from one place to the other.
    /// </summary>
    public IEnumerable<Piece> Label(string label)
    {
        if (IsVertical) return [WriteAt(PointAt(1, 0) + (0, LabelGap), Side.Below)];
        var beside = WriteAt(PointAt(1, 0) + (LabelGap, 0), Side.Left);
        var below = WriteAt(PointAt(0.5, 0) - (0, MarkLength + Gap + NumberSize), Side.Above);

        return new[] { beside.Faded(PartCrossed), below.Faded(1 - PartCrossed) }.Where(piece => piece.Opacity > 0);

        Silhouette WriteAt(Point at, Side anchor) => Write(label, at, LabelSize, anchor, NumberFamily);
    }

    /// <summary>
    /// A point beside the axis, by how far along it is, from 0 to 1, and how far above it or, for the y axis, to the
    /// right of it.
    /// </summary>
    private Point PointAt(double fraction, double beside)
    {
        var along = (fraction - 0.5) * Length;

        return IsVertical ? (Level + beside, along) : (along, Level + beside);
    }

    private Line LineBetween(Point from, Point to) =>
        new([from, to], new Stroke(SceneColor.Quiet, LinePerLineWidth * Theme.LineWidth)) { Family = LineFamily };

    private Silhouette NumberAt(Tick tick) => Write(
        WordsOf(tick),
        PointAt(Limits.FractionOf(tick.Value), -MarkLength - Gap),
        NumberSize,
        IsVertical ? Side.Right : Side.Above,
        NumberFamily);

    /// <summary>
    /// A number with a plate in the colour of the background behind it, so that it can be read over a graph or a bar.
    /// </summary>
    private Piece[] PutInFront(Silhouette number)
    {
        // the line around it makes the corners round, and it is no larger than the room of the number without that
        var box = Box.Around(number.Extent);
        var center = box.Center;
        var (x, y) = (box.Width / 2, DigitPerLine * box.Height / 2);
        Point[] corners = [center + (-x, -y), center + (x, -y), center + (x, y), center + (-x, y)];
        var plate = new Area(corners, SceneColor.Background, new Stroke(SceneColor.Background, PlateLineWidth));

        return [plate with { Family = PlateFamily, IsInFront = true }, number with { IsInFront = true }];
    }

    /// <summary>1 if the other axis goes through a mark, and 0 if not. It is between them on the way.</summary>
    private double PartAtCrossing(Tick tick) =>
        Limits.PartOf(limits => Math.Abs(tick.Value - limits.Nearest(0)) <= 1e-9 * limits.Width);

    /// <summary>1 if there is room for all numbers, 2 if only for every second one, and so on.</summary>
    private int FindStep(Limits home, Tick[] ticks)
    {
        if (ticks.Length < 2) return 1;
        var distance = (ticks[1].Value - ticks[0].Value) / home.Width * Length;
        var needed = IsVertical
            ? SmallestLineHeight * NumberSize
            : ticks.Max(tick => Wording.Of(WordsOf(tick), anchor: null).Box.Width) * NumberSize + SmallestGap;

        return Steps.FirstOrDefault(step => step * distance >= needed, Steps[^1]);
    }

    // a hyphen is too short beside the plus of a formula
    private static string WordsOf(Tick tick) => tick.Label.Replace('-', '\u2212');

    private static Silhouette Write(string words, Point at, double size, Side anchor, int family) =>
        Wording.Of(words, anchor).Pieces[0] with
        {
            Place = new Similarity(at, angle: 0, size),
            Color = SceneColor.Quiet,
            Family = family,
        };
}

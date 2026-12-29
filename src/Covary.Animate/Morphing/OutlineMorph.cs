using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Bends one outline into another: an area, a round spot or a line. A closed one becomes a line by being pressed flat
/// onto it.
/// </summary>
internal sealed class OutlineMorph : PartialMorph
{
    // on a spot as high as a tenth of the picture, no side is a twentieth of a pixel off
    private const int CornersOfDisc = 64;

    private readonly Correspondence _correspondence;

    // how far the second was turned against the first when that was found out
    private readonly double _turn;

    public OutlineMorph(Piece from, Piece to)
    {
        var (a, b) = LooksOf(from, to);
        _turn = to.Angle - from.Angle;

        _correspondence = Correspondence.Between(
            new MeasuredLine(a.Points, a.IsClosed), new MeasuredLine(b.Points, b.IsClosed), a.IsOrdered, b.IsOrdered);
    }

    public override IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        var (first, second) = (from[0], to[0]);
        var (a, b) = LooksOf(first, second);
        var points = _correspondence.At(a.Points, b.Points, fraction, second.Angle - first.Angle - _turn);

        var fill = SceneColor.Lerp(a.Fill, b.Fill, fraction);
        var stroke = Mix(a.Stroke, b.Stroke, fraction);
        Piece whole = a.IsClosed
            ? new Area(points, fill, stroke)
            : new Line(points, stroke!.Value, Math.Max(0, double.Lerp(a.HeadSize, b.HeadSize, fraction)));
        yield return (0, whole with
        {
            Opacity = Math.Clamp(double.Lerp(first.Opacity, second.Opacity, fraction), 0, 1),
        });

        // a head and dashes cannot be pressed out of an area, so such a line fades beside it
        if (!a.IsClosed) yield break;
        if (first is Line && IsOrdered(first))
        {
            yield return (0, FadeAcross.Bring(first, second, fraction).Faded(FadeAcross.Leaving(fraction)));
        }

        if (second is Line && IsOrdered(second))
        {
            yield return (0, FadeAcross.Bring(second, first, 1 - fraction).Faded(FadeAcross.Coming(fraction)));
        }
    }

    /// <summary>What two pieces look like as outlines. Either both are closed, or both have two ends.</summary>
    private static (Looks, Looks) LooksOf(Piece first, Piece second)
    {
        var areLines = first is Line && second is Line;

        return (Of(first), Of(second));

        Looks Of(Piece piece) => piece switch
        {
            Line line when areLines =>
                new Looks(line.Points, IsClosed: false, Fill: null, line.Stroke, line.HeadSize, IsOrdered(line)),

            // there and back, which has nothing inside
            Line line => new Looks(
                [.. line.Points, .. line.Points.Skip(1).SkipLast(1).Reverse()],
                IsClosed: true,
                Fill: null,
                IsOrdered(line) ? null : line.Stroke),
            Area area => new Looks(
                area.Corners, IsClosed: true, area.Fill, area.Outline, IsOrdered: area.Outline?.Gaps > 0),
            Disc disc => new Looks(
                [
                    .. Enumerable.Range(0, CornersOfDisc)
                        .Select(k => disc.Center + Point.Polar(disc.Radius, 2 * Math.PI * k / CornersOfDisc))
                ],
                IsClosed: true,
                disc.Color,
                Stroke: null),
            _ => throw new NotSupportedException($"A {piece.GetType().Name} has no outline that can be bent"),
        };
    }

    // whether one sees in which direction it is drawn
    private static bool IsOrdered(Piece piece) => piece is Line { HeadSize: > 0 } or Line { Stroke.Gaps: > 0 };

    /// <summary>Part of the way to another stroke. One that comes from nothing fades in.</summary>
    private static Stroke? Mix(Stroke? from, Stroke? to, double fraction)
    {
        if (SceneColor.Lerp(from?.Color, to?.Color, fraction) is not { } color) return null;
        var (a, b) = (from ?? to!.Value, to ?? from!.Value);

        return new Stroke(
            color,
            Math.Max(0, double.Lerp(a.Width, b.Width, fraction)),
            Math.Clamp(double.Lerp(a.Gaps, b.Gaps, fraction), 0, 1));
    }

    private sealed record Looks(
        IReadOnlyList<Point> Points,
        bool IsClosed,
        SceneColor? Fill,
        Stroke? Stroke,
        double HeadSize = 0,
        bool IsOrdered = false);
}

using Covary.Animate.Geometry;

namespace Covary.Animate.Drawing;

/// <summary>Draws a piece bit by bit, as by hand: lines from their start, and a fill last.</summary>
internal static class Pen
{
    /// <summary>What there is of a piece when a fraction of it is drawn, from 0 to 1.</summary>
    public static IEnumerable<Piece> FirstPart(Piece piece, double fraction)
    {
        if (fraction == 1) return [piece];

        return piece switch
        {
            Line line => [line with { Points = FirstPart(line.Points, fraction) }],
            Area { Outline: { } outline } area =>
            [
                // the fill waits until the outline is halfway
                area with { Outline = null, Opacity = area.Opacity * Math.Max(0, 2 * fraction - 1) },
                new Line(FirstPart([.. area.Corners, area.Corners[0]], fraction), outline) { Opacity = area.Opacity },
            ],

            // there is no line to follow, so it fades in
            _ => [piece with { Opacity = piece.Opacity * fraction }],
        };
    }

    private static IReadOnlyList<Point> FirstPart(IReadOnlyList<Point> points, double fraction) =>
        Polyline.FirstPart(points, fraction * Polyline.Length(points));
}

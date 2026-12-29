using Covary.Animate.Geometry;

namespace Covary.Animate.Drawing;

/// <summary>
/// The shape of an arrow. It is worked out last, when the line is where it will be seen, because a head keeps its size
/// when the line is stretched.
/// </summary>
/// <param name="Shaft">The line without its last bit, which is under the head.</param>
/// <param name="Head">The three corners of the head, from the tip.</param>
internal sealed record Arrowhead(IReadOnlyList<Point> Shaft, IReadOnlyList<Point> Head)
{
    // both as in most drawings by hand: longer than it is wide, and easy to see on a thin line
    private const double LengthPerLineWidth = 5;
    private const double HalfWidthPerLength = 0.45;

    /// <summary>
    /// Splits a line in two. One shorter than the head is all head, and the width is in the units of the points.
    /// </summary>
    /// <param name="line">All of it, up to the tip.</param>
    /// <param name="lineWidth">The width of the shaft.</param>
    /// <param name="size">How large the head is, where 1 is a full one.</param>
    public static Arrowhead On(IReadOnlyList<Point> line, double lineWidth, double size = 1)
    {
        var length = Polyline.Length(line);
        var headLength = Math.Min(length, size * LengthPerLineWidth * lineWidth);

        // on a curve the head points from where the shaft ends, so it follows the last bit of it
        var shaft = Polyline.FirstPart(line, length - headLength);
        var (middle, tip) = (shaft[^1], line[^1]);
        var along = tip - middle;
        var side = HalfWidthPerLength * new Point(-along.Y, along.X);

        return new Arrowhead(shaft, [tip, middle + side, middle - side]);
    }
}

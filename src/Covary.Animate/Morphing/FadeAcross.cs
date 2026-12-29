using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Fades one piece out and another in, while both go from the place of the first to that of the second and take on its
/// size. This is for words and shapes, which cannot bend into each other.
/// </summary>
internal sealed class FadeAcross : PartialMorph
{
    // one is gone soon after the other begins to show. If they shared all of the time, both would be there halfway
    private const double Share = 0.6;

    /// <summary>How much there is still of what goes, a fraction of the way.</summary>
    public static double Leaving(double fraction) => 1 - fraction / Share;

    /// <summary>How much there is already of what comes.</summary>
    public static double Coming(double fraction) => Leaving(1 - fraction);

    /// <summary>What is left of the time in which nothing of what comes can be seen yet: from 1 to 0.</summary>
    public static double BeforeComing(double fraction) => Math.Clamp(1 - fraction / (1 - Share), 0, 1);

    public override IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        return
        [
            (0, Bring(from[0], to[0], fraction).Faded(Leaving(fraction))),
            (0, Bring(to[0], from[0], 1 - fraction).Faded(Coming(fraction))),
        ];
    }

    /// <summary>
    /// A piece a fraction of the way to where another is, and to its size. A shape is stretched to it, and a word is
    /// only made as large as fits.
    /// </summary>
    public static Piece Bring(Piece piece, Piece other, double fraction)
    {
        var (box, target) = (Box.Around(piece.Extent), Box.Around(other.Extent));
        var (x, y) = (Ratio(box.Width, target.Width), Ratio(box.Height, target.Height));
        var center = Point.Lerp(box.Center, target.Center, fraction);

        // an easing can go too far, but not through a point and out on the other side
        var scale = Math.Max(0, double.Lerp(1, Math.Min(x, y), fraction));
        var (stretchX, stretchY) = (double.Lerp(1, x, fraction), double.Lerp(1, y, fraction));

        return piece.Map(new Mapping(
            point => piece is Silhouette
                ? center + scale * (point - box.Center)
                : center + (stretchX * (point.X - box.Center.X), stretchY * (point.Y - box.Center.Y)),
            scale));

        // a line that lies flat has no height to stretch
        static double Ratio(double size, double other) => size > 0 ? other / size : 1;
    }
}

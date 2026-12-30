using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Fades some pieces out and others in, while all go from the place of the first to that of the second and take on its
/// size. This is for what cannot bend into each other, such as words and shapes.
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

    public override IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        var (first, second) = (BoxOf(from), BoxOf(to));

        // what goes is drawn with the last of what comes, on top of the rest
        return
        [
            .. from.Select((it, k) => new PieceOnTheWay(
                k, to.Count - 1, Bring(it, first, second, fraction).Faded(Leaving(fraction)))),
            .. to.Select((it, k) => new PieceOnTheWay(
                from.Count - 1, k, Bring(it, second, first, 1 - fraction).Faded(Coming(fraction)))),
        ];

        static Box BoxOf(IReadOnlyList<Piece> pieces) => Box.Around([.. pieces.SelectMany(piece => piece.Extent)]);
    }

    /// <summary>
    /// A piece on the way from one box to another, a fraction of which it has gone. A shape is stretched to the size of
    /// that, and a word is only made as large as fits.
    /// </summary>
    private static Piece Bring(Piece piece, Box box, Box target, double fraction)
    {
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

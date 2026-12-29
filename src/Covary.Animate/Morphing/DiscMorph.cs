using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>Turns a round spot into another one, which is round all the way.</summary>
internal sealed class DiscMorph : PartialMorph
{
    public override IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        var (a, b) = ((Disc)from[0], (Disc)to[0]);

        return
        [
            (0, new Disc(
                Point.Lerp(a.Center, b.Center, fraction),
                Math.Max(0, double.Lerp(a.Radius, b.Radius, fraction)),
                SceneColor.Lerp(a.Color, b.Color, fraction))
            {
                Opacity = Math.Clamp(double.Lerp(a.Opacity, b.Opacity, fraction), 0, 1),
            }),
        ];
    }
}

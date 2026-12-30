using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns one piece into another, or some into others. It is made for certain pieces, and also holds once those have
/// moved.
/// </summary>
internal abstract class PartialMorph
{
    /// <summary>What there is a fraction of the way.</summary>
    public abstract IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction);

    /// <summary>The one that suits two pieces best, of which at most one is words.</summary>
    public static PartialMorph Between(Piece from, Piece to) => (from, to) switch
    {
        (Silhouette, _) or (_, Silhouette) => new FadeAcross(),
        (Disc, Disc) => new DiscMorph(),
        _ => new OutlineMorph(from, to),
    };
}

/// <summary>A piece between two others, by their numbers. One of those is null if it only comes or goes.</summary>
internal readonly record struct PieceOnTheWay(int? From, int? To, Piece Piece);

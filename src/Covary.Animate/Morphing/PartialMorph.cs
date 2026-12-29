using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns one piece into another, or some words into others. It is made for certain pieces, and also holds once those
/// have moved.
/// </summary>
internal abstract class PartialMorph
{
    /// <summary>What there is a fraction of the way, and which of the second pieces each belongs to.</summary>
    public abstract IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction);

    /// <summary>The one that suits two pieces best.</summary>
    public static PartialMorph Between(Piece from, Piece to) => (from, to) switch
    {
        (Silhouette, Silhouette) => new LetterMorph([from], [to]),
        (Silhouette, _) or (_, Silhouette) => new FadeAcross(),
        (Disc, Disc) => new DiscMorph(),
        _ => new OutlineMorph(from, to),
    };
}

using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>Fades what has nothing to turn into, or what nothing turns into, where it is.</summary>
/// <param name="share">
/// The part of the way that this takes: the first part for what goes, and the last for what comes.
/// </param>
internal sealed class FadeInPlace(double share) : PartialMorph
{
    public override IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction) =>
    [
        .. from.Select((piece, k) => new PieceOnTheWay(k, null, piece.Faded(1 - fraction / share))),
        .. to.Select((piece, k) => new PieceOnTheWay(null, k, piece.Faded(1 - (1 - fraction) / share))),
    ];
}

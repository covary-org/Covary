using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>Which piece of a list is meant, or which letter of it if there is one.</summary>
internal readonly record struct PieceIndex(int Piece, int? Letter = null)
{
    public static PieceIndex[] All(IReadOnlyList<Piece> pieces) =>
        [.. pieces.Select((_, k) => new PieceIndex(k))];

    public Piece In(IReadOnlyList<Piece> pieces) => Letter is { } letter
        ? ((Silhouette)pieces[Piece]).OnlyPart(letter)
        : pieces[Piece];
}

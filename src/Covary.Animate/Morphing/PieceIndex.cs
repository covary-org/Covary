using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Which piece of a list is meant, or only one letter of a text, or only the part of a line through some places on it.
/// </summary>
internal readonly record struct PieceIndex(int Piece, int? Letter = null, PlaceOnLine[]? Places = null)
{
    public static PieceIndex[] All(IReadOnlyList<Piece> pieces) =>
        [.. pieces.Select((_, k) => new PieceIndex(k))];

    public Piece In(IReadOnlyList<Piece> pieces) => (Letter, Places) switch
    {
        ({ } letter, _) => ((Silhouette)pieces[Piece]).OnlyPart(letter),
        (_, { } places) => PartOf((Line)pieces[Piece], places),
        _ => pieces[Piece],
    };

    // an arrowhead is on the last part
    private static Line PartOf(Line line, PlaceOnLine[] places) => line with
    {
        Points = [.. places.Select(place => place.On(line.Points))],
        HeadSize = places[^1] == PlaceOnLine.At(line.Points.Count - 1) ? line.HeadSize : 0,
    };
}

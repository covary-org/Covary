using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns some pieces into others. Which goes to which is found out once, and holds as long as the pieces only move,
/// change their colours or are bent. If there are fewer on one side, several come out of one, or go into one.
/// </summary>
/// <remarks>
/// Outlines bend into each other. Letters that two texts have in common go to their new places, and the others fade, as
/// nobody can read a letter that is half another. For the same reason words fade over to a shape.
/// </remarks>
internal sealed class Morph
{
    private readonly List<PartOnTheWay> _parts = [];
    private readonly (Type Kind, int Count)[] _from;
    private readonly (Type Kind, int Count)[] _to;

    public Morph(IReadOnlyList<Piece> from, IReadOnlyList<Piece> to)
    {
        (_from, _to) = (FormOf(from), FormOf(to));

        foreach (var (some, others) in ShareByFamily(from, to))
        {
            Piece[] first = [.. some.Select(index => index.In(from))];
            Piece[] second = [.. others.Select(index => index.In(to))];
            if (first.All(IsText) && second.All(IsText) && !AreCopies(first, second))
                _parts.Add(new PartOnTheWay(some, others, new LetterMorph(first, second), One, One));
            else if (second.Length > 1 && !second.Any(IsText))
                AddPairs(TakeApart(some, from), others, from, to);
            else if (first.Length > 1 && !first.Any(IsText))
                AddPairs(some, TakeApart(others, to), from, to);
            else
                AddPairs(some, others, from, to);
        }
    }

    private static OverlappingCopy One { get; } = new(1, IsMain: true);

    /// <summary>
    /// Whether it also holds for these: as many pieces of the same kinds, with as many points and letters.
    /// </summary>
    public bool Fits(IReadOnlyList<Piece> from, IReadOnlyList<Piece> to) =>
        FormOf(from).SequenceEqual(_from) && FormOf(to).SequenceEqual(_to);

    /// <summary>
    /// What there is a fraction of the way from the first pieces to the second, and which of the second each belongs
    /// to. An easing can take the fraction a little out of 0 to 1.
    /// </summary>
    public IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        // no shape comes out of nothing, and none goes into it
        if (from.Count == 0) return to.Select((piece, k) => (k, piece.Faded(fraction)));
        if (to.Count == 0) return from.Select(piece => (0, piece.Faded(1 - fraction)));

        return _parts.SelectMany(part =>
        {
            Piece[] first = [.. part.From.Select(index => part.OfFirst.Of(index.In(from), fraction))];
            Piece[] second = [.. part.To.Select(index => part.OfSecond.Of(index.In(to), 1 - fraction))];

            return part.Morph.At(first, second, fraction).Select(it => (part.To[it.To].Piece, it.Piece));
        });
    }

    /// <summary>
    /// Deals out the longer of two lists over the shorter in order. Each part has one of the shorter, and one or
    /// several of the longer.
    /// </summary>
    public static IEnumerable<(T[] From, T[] To)> Share<T>(T[] from, T[] to)
    {
        var count = Math.Min(from.Length, to.Length);

        return Enumerable.Range(0, count).Select(k => (Deal(from, k), Deal(to, k)));

        // k n / count, rounded up, is where part k of n begins
        T[] Deal(T[] all, int k) => all[Start(all.Length, k)..Start(all.Length, k + 1)];
        int Start(int length, int k) => (int)(((long)k * length + count - 1) / count);
    }

    /// <summary>The same for pieces, within each family if both sides have the same ones.</summary>
    private static IEnumerable<(PieceIndex[] From, PieceIndex[] To)> ShareByFamily(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to)
    {
        var (mine, its) = (PieceIndex.All(from), PieceIndex.All(to));
        var families = from.Select(piece => piece.Family).ToHashSet();
        if (!families.SetEquals(to.Select(piece => piece.Family))) return Share(mine, its);

        return families.SelectMany(family => Share(
            [.. mine.Where(index => index.In(from).Family == family)],
            [.. its.Where(index => index.In(to).Family == family)]));
    }

    private void AddPairs(
        PieceIndex[] some, PieceIndex[] others, IReadOnlyList<Piece> from, IReadOnlyList<Piece> to)
    {
        foreach (var (first, second) in Share(some, others))
        {
            // of several, the one in the middle has the shortest way
            foreach (var a in first)
            {
                foreach (var b in second)
                {
                    _parts.Add(new PartOnTheWay(
                        [a],
                        [b],
                        PartialMorph.Between(a.In(from), b.In(to)),
                        OfFirst: new OverlappingCopy(second.Length, IsMain: b == second[second.Length / 2]),
                        OfSecond: new OverlappingCopy(first.Length, IsMain: a == first[first.Length / 2])));
                }
            }
        }
    }

    /// <summary>The letters of a text one by one, so that each of several shapes gets some of them.</summary>
    private static PieceIndex[] TakeApart(PieceIndex[] indices, IReadOnlyList<Piece> pieces) =>
    [
        .. indices.SelectMany(index => index.In(pieces) is Silhouette { Parts.Count: > 0 } text
            ? Enumerable.Range(0, text.Parts.Count).Select(letter => index with { Letter = letter })
            : [index]),
    ];

    /// <summary>
    /// Whether one text turns into several that each want the same letters of it, or the other way round. A sentence
    /// that comes apart into its words is not that.
    /// </summary>
    private static bool AreCopies(Piece[] first, Piece[] second)
    {
        if (first.Length == second.Length) return false;
        var letters = new LetterMorph(first, second);

        return second.Length > 1
            ? second.Index().Any(it => !letters.HasAnyTo(it.Index) && new LetterMorph(first, [it.Item]).HasAnyTo(0))
            : first.Index().Any(
                it => !letters.HasAnyFrom(it.Index) && new LetterMorph([it.Item], second).HasAnyFrom(0));
    }

    private static bool IsText(Piece piece) => piece is Silhouette;

    private static (Type, int)[] FormOf(IReadOnlyList<Piece> pieces) =>
    [
        .. pieces.Select(piece => (piece.GetType(), piece switch
        {
            Line line => line.Points.Count,
            Area area => area.Corners.Count,
            Silhouette text => text.Parts.Count,
            _ => 1,
        })),
    ];

    /// <summary>What a part of the pieces turns into, and whether those are one of several copies.</summary>
    private sealed record PartOnTheWay(
        PieceIndex[] From, PieceIndex[] To, PartialMorph Morph, OverlappingCopy OfFirst, OverlappingCopy OfSecond);
}

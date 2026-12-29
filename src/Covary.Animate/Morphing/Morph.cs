using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns some pieces into others. Which goes to which is found out once, and holds as long as the pieces only move,
/// change their colours or are bent.
/// </summary>
/// <remarks>
/// Words go to words, closed shapes to closed shapes, and lines to lines. If there are fewer on one side, several come
/// out of one, or go into one. A kind that only the first have goes to one that only the second have, and what is left
/// over after that fades. Outlines bend into each other, but a letter that is half another cannot be read, so words
/// fade over to a shape, and so does a grid.
/// </remarks>
internal sealed class Morph
{
    // the rest is nearly in its place by then, so that what comes alone is not in its way, or in the open for long
    private const double TimeToFade = 0.1;

    private readonly List<Part> _parts = [];
    private readonly object[] _from;
    private readonly object[] _to;

    /// <param name="from">What goes.</param>
    /// <param name="to">What comes.</param>
    /// <param name="areOnShapes">Whether words are on cards, so that each text has to stay on its own.</param>
    /// <param name="onlyFades">Whether nothing bends or travels, for what is something else in each picture.</param>
    public Morph(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, bool areOnShapes = false, bool onlyFades = false)
    {
        (_from, _to) = (FormOf(from), FormOf(to));

        var (mine, its) = (PieceIndex.All(from), PieceIndex.All(to));
        if (from.Count == 0 || to.Count == 0)
        {
            Add(mine, its, new FadeInPlace(share: 1));
            return;
        }

        if (onlyFades)
        {
            Add(mine, its, AreWords(from.Concat(to)) ? new LetterMorph(from, to, onlyFades: true) : new FadeAcross());
            return;
        }

        // what is left of a line around a shape cannot close again, so only the inside turns into something
        PieceIndex[] cut = [.. mine.Where(index => IsCut(index.In(from)))];
        PieceIndex[] cutToo = [.. its.Where(index => IsCut(index.In(to)))];
        if (cut.Length + cutToo.Length > 0) Add(cut, cutToo, new FadeInPlace(TimeToFade));

        // the lines of a grid that go up are a family, and so are those that go across
        var first = mine.Except(cut).ToLookup(index => KeyOf(index.In(from)));
        var second = its.Except(cutToo).ToLookup(index => KeyOf(index.In(to)));
        foreach (var some in first.Where(some => second.Contains(some.Key)))
        {
            PieceIndex[] others = [.. second[some.Key]];
            if (some.All(index => index.In(from) is Silhouette))
                Add([.. some], others, new LetterMorph(In(some, from), In(others, to), areOnShapes));
            else
                AddPairs([.. some], others, from, to);
        }

        var (alone, aloneToo) = (FindAlone(first, second), FindAlone(second, first));
        for (var k = 0; k < Math.Max(alone.Length, aloneToo.Length); k++)
        {
            if (k >= aloneToo.Length) Add(alone[k], [], new FadeInPlace(TimeToFade));
            else if (k >= alone.Length) Add([], aloneToo[k], new FadeInPlace(TimeToFade));
            else AddOtherKind(alone[k], aloneToo[k], from, to);
        }
    }

    private static OverlappingCopy One { get; } = new(1, IsMain: true);

    /// <summary>
    /// Whether it also holds for these: as many pieces of the same kinds, with as many points, and the same letters.
    /// </summary>
    public bool Fits(IReadOnlyList<Piece> from, IReadOnlyList<Piece> to) =>
        FormOf(from).SequenceEqual(_from) && FormOf(to).SequenceEqual(_to);

    /// <summary>
    /// What there is a fraction of the way from the first pieces to the second. An easing can take the fraction a
    /// little out of 0 to 1.
    /// </summary>
    public IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction) => _parts.SelectMany(part =>
        {
            Piece[] first = [.. part.From.Select(index => part.OfFirst.Of(index.In(from), fraction))];
            Piece[] second = [.. part.To.Select(index => part.OfSecond.Of(index.In(to), 1 - fraction))];

            return part.Morph.At(first, second, fraction).Select(it => new PieceOnTheWay(
                it.From is { } i ? part.From[i].Piece : null,
                it.To is { } k ? part.To[k].Piece : null,
                it.Piece));
        });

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

    private static bool IsCut(Piece piece) => piece is Line { IsAroundFill: true };

    private static bool AreWords(IEnumerable<Piece> pieces) => pieces.All(piece => piece is Silhouette);

    private static (Kind Kind, int Family) KeyOf(Piece piece) => (Kinds.KindOf(piece), piece.Family);

    private static Piece[] In(IEnumerable<PieceIndex> indices, IReadOnlyList<Piece> pieces) =>
        [.. indices.Select(index => index.In(pieces))];

    /// <summary>The pieces of each kind that the other side does not have.</summary>
    private static PieceIndex[][] FindAlone(
        ILookup<(Kind Kind, int Family), PieceIndex> side, ILookup<(Kind Kind, int Family), PieceIndex> other) =>
    [
        .. side.Where(some => !other.Contains(some.Key))
            .GroupBy(some => some.Key.Kind, (kind, all) => (Kind: kind, All: all.SelectMany(it => it).ToArray()))
            .OrderBy(it => it.Kind)
            .Select(it => it.All),
    ];

    private void Add(PieceIndex[] some, PieceIndex[] others, PartialMorph morph) =>
        _parts.Add(new Part(some, others, morph, One, One));

    private void AddOtherKind(
        PieceIndex[] some, PieceIndex[] others, IReadOnlyList<Piece> from, IReadOnlyList<Piece> to)
    {
        // to a single shape, several words are one thing. If it came once for each of them, the copies would slide over
        // each other until they meet
        var (mine, its) = (In(some, from), In(others, to));
        var isOneForWords = (AreWords(mine) && its.Length == 1) || (mine.Length == 1 && AreWords(its));
        if (isOneForWords || mine.Concat(its).Any(piece => Kinds.KindOf(piece) == Kind.Grid))
        {
            Add(some, others, new FadeAcross());
            return;
        }

        AddPairs(
            others.Length > 1 ? TakeApart(some, from) : some,
            some.Length > 1 ? TakeApart(others, to) : others,
            from,
            to);
    }

    /// <summary>Deals out pieces of one kind, or of two different ones.</summary>
    private void AddPairs(
        PieceIndex[] some, PieceIndex[] others, IReadOnlyList<Piece> from, IReadOnlyList<Piece> to)
    {
        foreach (var (one, other) in Share(some, others))
        {
            // each has a part of its own, or all are copies. Of several, the one in the middle has the shortest way
            var (first, second) = (CutLine(one, from, other, to), CutLine(other, to, one, from));
            var isAlone = first.Length == second.Length;
            foreach (var (a, b) in isAlone ? first.Zip(second) : first.SelectMany(_ => second, (a, b) => (a, b)))
            {
                _parts.Add(new Part(
                    [a],
                    [b],
                    PartialMorph.Between(a.In(from), b.In(to)),
                    OfFirst: isAlone ? One : new OverlappingCopy(second.Length, IsMain: b == second[second.Length / 2]),
                    OfSecond: isAlone ? One : new OverlappingCopy(first.Length, IsMain: a == first[first.Length / 2])));
            }
        }
    }

    /// <summary>
    /// A line in as many parts as several shapes turn into it, or come out of it, so that each has its own. Several
    /// lines keep it whole, as a viewer follows each of them.
    /// </summary>
    private static PieceIndex[] CutLine(
        PieceIndex[] one, IReadOnlyList<Piece> pieces, PieceIndex[] several, IReadOnlyList<Piece> others)
    {
        if (several.Length == 1 || one is not [var only] || only.In(pieces) is not Line line
            || several.Any(index => index.In(others) is Line))
        {
            return one;
        }

        var whole = new MeasuredLine(line.Points, isClosed: false);
        double n = several.Length;

        return [.. several.Select((_, k) => only with { Places = [.. whole.PlacesBetween(k / n, (k + 1) / n)] })];
    }

    /// <summary>The letters of a text one by one, so that each of several shapes gets some of them.</summary>
    private static PieceIndex[] TakeApart(PieceIndex[] indices, IReadOnlyList<Piece> pieces) =>
    [
        .. indices.SelectMany(index => index.In(pieces) is Silhouette { Parts.Count: > 0 } text
            ? Enumerable.Range(0, text.Parts.Count).Select(letter => index with { Letter = letter })
            : [index]),
    ];

    // how many points there are, or which letters. The same letter has the same lines wherever it is
    private static object[] FormOf(IReadOnlyList<Piece> pieces) =>
    [
        .. pieces.SelectMany(piece => piece switch
        {
            Line line => [typeof(Line), line.Points.Count],
            Area area => [typeof(Area), area.Corners.Count],
            Silhouette text => [typeof(Silhouette), .. text.Parts.Select(part => part.Lines)],
            _ => (object[])[piece.GetType()],
        }),
    ];

    /// <summary>What a part of the pieces turns into, and whether those are one of several copies.</summary>
    private sealed record Part(
        PieceIndex[] From, PieceIndex[] To, PartialMorph Morph, OverlappingCopy OfFirst, OverlappingCopy OfSecond);
}

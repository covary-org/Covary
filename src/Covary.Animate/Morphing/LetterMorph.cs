using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns words into other words. Letters that both have in the same order go to their new places. The others fade, and
/// keep their distance from the nearest of those. In a gap between two that closes, they shrink with that. If no letter
/// is in both, they go along with their text to where the other one is.
/// </summary>
internal sealed class LetterMorph : PartialMorph
{
    // in lines of text. A letter does not cross others on such a short way
    private const double Nearby = 0.1;

    // of letters in a gap that has closed. They are not seen by then, but can still be turned back
    private const double SmallestScale = 1e-6;

    private readonly Traveler[] _traveling;

    // of the first texts, and of the second
    private readonly Company[] _leaving;
    private readonly Company[] _coming;

    /// <summary>Between one or several texts and others. All pieces have to be silhouettes.</summary>
    /// <param name="from">The first texts.</param>
    /// <param name="to">The second texts.</param>
    /// <param name="areOnShapes">Whether they are on cards, so that each text has to stay on its own.</param>
    /// <param name="onlyFades">Whether all letters fade, whatever the texts say.</param>
    public LetterMorph(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, bool areOnShapes = false, bool onlyFades = false)
    {
        Silhouette[] mine = [.. from.Cast<Silhouette>()];
        Silhouette[] its = [.. to.Cast<Silhouette>()];

        _traveling = onlyFades ? [] : FindTraveling(LettersOf(mine), LettersOf(its));
        Letter[] taken = [.. _traveling.Select(it => it.From)];
        Letter[] given = [.. _traveling.Select(it => it.To)];
        _leaving = FindCompanies(mine, its, taken, given, areOnShapes);
        _coming = FindCompanies(its, mine, given, taken, areOnShapes);
    }

    public override IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        Silhouette[] mine = [.. from.Cast<Silhouette>()];
        Silhouette[] its = [.. to.Cast<Silhouette>()];

        foreach (var it in _leaving)
            yield return new PieceOnTheWay(it.Text, it.Partner, Fade(it, mine, its, fraction));
        foreach (var it in _coming)
            yield return new PieceOnTheWay(it.Partner, it.Text, Fade(it, its, mine, 1 - fraction));

        foreach (var together in _traveling.GroupBy(it => (From: it.From.Text, To: it.To.Text, it.OfFrom, it.OfTo)))
        {
            var (first, second, ofFrom, ofTo) = together.Key;
            var (a, b) = (ofFrom.Of(mine[first], fraction), ofTo.Of(its[second], 1 - fraction));
            yield return new PieceOnTheWay(first, second, Carry((Silhouette)a, (Silhouette)b, together, fraction));
        }

        // some letters of a side that fade, a distance away from there
        Piece Fade(Company company, Silhouette[] side, Silhouette[] other, double distance)
        {
            var own = side[company.Text];
            var move = company.Leader is { } leader
                ? FindMove(_traveling[leader], isFirst: side == mine)
                : FindMoveOfAll(side[company.Whole].Place, other[company.Partner].Place, distance);

            var place = move.After(own.Place);
            if (company.Gap is { } gap)
            {
                var room = (FindSpot(_traveling[gap.After]) - FindSpot(_traveling[gap.Before])).Length / place.Scale;
                place = place.After(Similarity.ScaleAbout(gap.Start, gap.FindScale(room)));
            }

            return (own.Only(company.Letters) with { Place = place })
                .Faded(FadeAcross.Leaving(distance));
        }

        // what takes a letter from its place in the first or the second text to where it is now
        Similarity FindMove(Traveler it, bool isFirst)
        {
            var (a, b) = (mine[it.From.Text].Place, its[it.To.Text].Place);
            var (spot, now) = (FindSpot(it), Similarity.Lerp(a, b, fraction));

            return isFirst ? a.To(now, it.From.Outline.Offset, spot) : b.To(now, it.To.Outline.Offset, spot);
        }

        Point FindSpot(Traveler it) => Point.Lerp(
            mine[it.From.Text].Place.Map(it.From.Outline.Offset),
            its[it.To.Text].Place.Map(it.To.Outline.Offset),
            fraction);

        // words that have been taken out of a text keep their distance from the rest of it
        static Similarity FindMoveOfAll(Similarity from, Similarity to, double distance)
        {
            var now = Similarity.Lerp(from, to, distance);

            return from.To(now, (0, 0), now.Center);
        }
    }

    /// <summary>The letters that go from one text to another, on their way.</summary>
    private static Silhouette Carry(
        Silhouette a, Silhouette b, IEnumerable<Traveler> letters, double fraction)
    {
        var place = Similarity.Lerp(a.Place, b.Place, fraction);

        return a with
        {
            // each in a straight line, whatever happens to the text around it
            Parts =
            [
                .. letters.Select(it => (From: a.Parts[it.From.Number], To: b.Parts[it.To.Number])).Select(it =>
                    it.From with
                    {
                        Offset = place.MapBack(
                            Point.Lerp(a.Place.Map(it.From.Offset), b.Place.Map(it.To.Offset), fraction)),
                    }),
            ],
            Place = place,
            WordOf = [.. letters.Select(it => it.To.Word)],
            Color = SceneColor.Lerp(a.Color, b.Color, fraction),
            Opacity = Math.Clamp(double.Lerp(a.Opacity, b.Opacity, fraction), 0, 1),
            Words = null,
        };
    }

    /// <summary>
    /// Which text each piece belongs to, by the number of the first piece of that. Words that have been taken out of a
    /// text are pieces of their own, and are read with the rest.
    /// </summary>
    private static int[] FindWholes(Silhouette[] pieces) =>
    [
        .. pieces.Select((piece, number) => piece.InWhole is { } its
            ? Array.FindIndex(pieces, it => it.InWhole?.Whole == its.Whole)
            : number),
    ];

    /// <summary>All letters in the order in which they are read.</summary>
    private static Letter[] LettersOf(Silhouette[] pieces)
    {
        var wholes = FindWholes(pieces);

        return
        [
            .. pieces
                .SelectMany((piece, number) => piece.Parts.Select((part, k) => new Letter(
                    wholes[number], piece.InWhole?.Numbers[k] ?? k, number, k, part, piece.WordOf[k])))
                .OrderBy(it => (it.Whole, it.Place)),
        ];
    }

    /// <summary>
    /// The letters that both sides have. A text that is left without any of them may say the same as one that has some:
    /// if one card with a word turns into three with that word, it comes out of the same letters three times.
    /// </summary>
    private static Traveler[] FindTraveling(Letter[] from, Letter[] to)
    {
        var areAsMany = CountTexts(from) == CountTexts(to);
        (Letter From, Letter To)[] found = [.. FindRuns(from, to, areAsMany)];
        Letter[] taken = [.. found.Select(it => it.From)];
        Letter[] given = [.. found.Select(it => it.To)];
        (Letter From, Letter To)[] all =
        [
            .. found,
            .. TextsWithout(from, taken).SelectMany(text => InFull(text, FindRuns(text, given))),
            .. TextsWithout(to, given).SelectMany(text => InFull(text, FindRuns(taken, text))),
        ];

        var (outOf, into) = (all.CountBy(it => it.From).ToDictionary(), all.CountBy(it => it.To).ToDictionary());

        return
        [
            .. all.Select((it, k) => new Traveler(
                it.From,
                it.To,
                new OverlappingCopy(outOf[it.From], IsMain: k < found.Length),
                new OverlappingCopy(into[it.To], IsMain: k < found.Length))),
        ];

        static (Letter, Letter)[] InFull(Letter[] text, IEnumerable<(Letter, Letter)> pairs) =>
            pairs.ToArray() is var all && all.Length == text.Length ? all : [];

        static int CountTexts(Letter[] side) => side.Select(it => it.Whole).Distinct().Count();

        static IEnumerable<Letter[]> TextsWithout(Letter[] side, Letter[] traveling) => side
            .GroupBy(it => it.Whole)
            .Where(text => !traveling.Any(it => it.Whole == text.Key))
            .Select(text => text.ToArray());
    }

    /// <summary>
    /// The letters that fade, in runs between traveling ones, so that a word stays together and so do several. Each run
    /// goes along with the traveling letter that is closest to it.
    /// </summary>
    private static Company[] FindCompanies(
        Silhouette[] side, Silhouette[] other, Letter[] traveling, Letter[] partners, bool areOnShapes)
    {
        var done = traveling.ToHashSet();
        int[] texts = [.. FindWholes(side).Distinct()];
        int[] others = [.. FindWholes(other).Distinct()];

        return [.. LettersOf(side).GroupBy(it => it.Whole).SelectMany(text => FindRunsOf(text.Key, [.. text]))];

        IEnumerable<Company> FindRunsOf(int text, Letter[] letters)
        {
            // the text on the other side that has the place of this one: the middle one if there are several
            var partner = others[(2 * Array.IndexOf(texts, text) + 1) * others.Length / (2 * texts.Length)];

            // a word on a card of its own does not go along with the word on another one
            int[] leaders =
                [.. Enumerable.Range(0, traveling.Length).Where(k => !areOnShapes || traveling[k].Whole == text)];

            // letters that follow each other are as far from their numbers here
            return letters.Where(it => !done.Contains(it)).Index()
                .GroupBy(it => leaders.Length == 0 ? 0 : it.Item.Place - it.Index, it => it.Item)
                .SelectMany(run =>
                {
                    var gap = FindGap([.. run]);
                    int? leader = leaders.Length == 0
                        ? null
                        : gap?.Before ?? leaders.MinBy(k => run.Min(DistanceTo(traveling[k])));

                    return run.GroupBy(it => it.Text, it => it.Number)
                        .Select(it => new Company(it.Key, [.. it], text, partner, leader, gap));
                });
        }

        // between two letters that are on one line in both texts
        Gap? FindGap(Letter[] run)
        {
            int[] own = [.. Enumerable.Range(0, traveling.Length).Where(k => traveling[k].Whole == run[0].Whole)];
            int[] before = [.. own.Where(k => traveling[k].Place < run[0].Place)];
            int[] after = [.. own.Where(k => traveling[k].Place > run[0].Place)];
            if (before.Length == 0 || after.Length == 0) return null;

            var (first, last) = (before.MaxBy(k => traveling[k].Place), after.MinBy(k => traveling[k].Place));
            if (!AreOnOneLine(traveling[first], traveling[last]) || !AreOnOneLine(partners[first], partners[last]))
                return null;

            var x = run.SelectMany(it => it.Outline.ToPolylines(stepsPerCurve: 1)).SelectMany(line => line)
                .Select(point => point.X).ToArray();
            var (from, to) = (traveling[first].Outline.Offset, traveling[last].Outline.Offset);

            return new Gap(first, last, Start: (x.Min(), from.Y), Width: x.Max() - x.Min(), Room: to.X - from.X);
        }

        static bool AreOnOneLine(Letter one, Letter other) =>
            one.Whole == other.Whole && one.Outline.Offset.Y == other.Outline.Offset.Y;

        Func<Letter, double> DistanceTo(Letter other) => it => (PlaceOf(it) - PlaceOf(other)).Length;
        Point PlaceOf(Letter letter) => side[letter.Text].Place.Map(letter.Outline.Offset);
    }

    /// <summary>
    /// The longest common subsequence of both texts, in runs of letters that are side by side in both. A few letters
    /// out of a long word are left out unless they stay where they are, as they would only cross the others.
    /// </summary>
    /// <param name="from">The letters of the first texts.</param>
    /// <param name="to">The letters of the second texts.</param>
    /// <param name="areAsMany">Whether each text has one in the place of it on the other side.</param>
    private static IEnumerable<(Letter From, Letter To)> FindRuns(
        Letter[] from, Letter[] to, bool areAsMany = false)
    {
        // the most points for the letters from i and k on. A pair gives one, and another one if it goes on a run, so
        // that whole words are found before letters that lie about. In paired, the two letters at i and k are a pair
        var best = new int[from.Length + 1, to.Length + 1];
        var paired = new int[from.Length + 1, to.Length + 1];
        for (var i = from.Length - 1; i >= 0; i--)
        {
            for (var k = to.Length - 1; k >= 0; k--)
            {
                if (from[i].IsSameAs(to[k])) paired[i, k] = 1 + Math.Max(best[i + 1, k + 1], GoOn(i, k));
                best[i, k] = Math.Max(paired[i, k], Math.Max(best[i + 1, k], best[i, k + 1]));
            }
        }

        var run = new List<(Letter From, Letter To)>();
        for (var (i, k) = (0, 0); i < from.Length && k < to.Length;)
        {
            var mustGoOn = run.Count > 0 && GoOn(i - 1, k - 1) >= best[i, k];
            if (paired[i, k] > 0 && (mustGoOn || paired[i, k] == best[i, k]))
            {
                run.Add((from[i++], to[k++]));
                continue;
            }

            foreach (var pair in run.Where(IsWorthIt)) yield return pair;
            run.Clear();
            if (best[i + 1, k] == best[i, k]) i++;
            else k++;
        }

        foreach (var pair in run.Where(IsWorthIt)) yield return pair;

        int GoOn(int i, int k) => paired[i + 1, k + 1] > 0 ? paired[i + 1, k + 1] + 1 : 0;

        // the % of 91% and 94% stays where it is, and "arriv" goes from arriving to arrived, but not "ve" from five to
        // curve
        bool IsWorthIt((Letter From, Letter To) it) =>
            (areAsMany && it.From.Whole == it.To.Whole
                && (it.To.Outline.Offset - it.From.Outline.Offset).Length < Nearby)
            || (IsHalfOfWord(it.From, run.Select(pair => pair.From), from)
                && IsHalfOfWord(it.To, run.Select(pair => pair.To), to));

        static bool IsHalfOfWord(Letter letter, IEnumerable<Letter> run, Letter[] all) =>
            2 * run.Count(letter.IsInWordOf) >= all.Count(letter.IsInWordOf);
    }

    /// <summary>A letter that both sides have. It can be one of several copies on either.</summary>
    private readonly record struct Traveler(Letter From, Letter To, OverlappingCopy OfFrom, OverlappingCopy OfTo);

    /// <summary>Letters of one piece that fade.</summary>
    /// <param name="Text">The number of the piece.</param>
    /// <param name="Letters">Their numbers in it.</param>
    /// <param name="Whole">The first piece of their text.</param>
    /// <param name="Partner">The first piece of the text on the other side that has the place of theirs.</param>
    /// <param name="Leader">The number of the traveler that they go along with, or null to go to the partner.</param>
    /// <param name="Gap">The gap that they are in, if there is one.</param>
    private sealed record Company(
        int Text, IReadOnlyList<int> Letters, int Whole, int Partner, int? Leader, Gap? Gap);

    /// <summary>Between two travelers, in the coordinates of a text.</summary>
    /// <param name="Before">The number of the one on the left.</param>
    /// <param name="After">The number of the one on the right.</param>
    /// <param name="Start">Where the letters in the gap begin.</param>
    /// <param name="Width">How wide those are.</param>
    /// <param name="Room">How far the two are from each other in this text.</param>
    private sealed record Gap(int Before, int After, Point Start, double Width, double Room)
    {
        /// <summary>How small the letters have to be when the two are that far from each other.</summary>
        public double FindScale(double room) => Math.Clamp(1 + (room - Room) / Width, SmallestScale, 1);
    }

    /// <summary>A letter. The same one has the same lines wherever it is.</summary>
    /// <param name="Whole">The first piece of its text.</param>
    /// <param name="Place">Its number in the whole text.</param>
    /// <param name="Text">The piece that it is in.</param>
    /// <param name="Number">Its number in that.</param>
    /// <param name="Outline">What it looks like, and where it is in the text.</param>
    /// <param name="Word">The number of its word in the whole text.</param>
    private readonly record struct Letter(int Whole, int Place, int Text, int Number, Outline Outline, int Word)
    {
        public bool IsSameAs(Letter other) => ReferenceEquals(Outline.Lines, other.Outline.Lines);

        public bool IsInWordOf(Letter other) => (Whole, Word) == (other.Whole, other.Word);
    }
}

using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns words into other words. Letters that both have in the same order go to their new places. The others fade, and
/// keep their distance from the nearest of those. If there are none, they go along with their text to where the other
/// one is.
/// </summary>
internal sealed class LetterMorph : PartialMorph
{
    // in lines of text. A letter does not cross others on such a short way
    private const double Nearby = 0.1;

    private readonly Traveler[] _traveling;

    // of the first texts, and of the second
    private readonly Company[] _leaving;
    private readonly Company[] _coming;

    /// <summary>Between one or several texts and others. All pieces have to be silhouettes.</summary>
    /// <param name="from">The first texts.</param>
    /// <param name="to">The second texts.</param>
    /// <param name="areOnShapes">Whether there are shapes with them, which each text has to stay on.</param>
    /// <param name="onlyFades">Whether all letters fade, whatever the texts say.</param>
    public LetterMorph(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, bool areOnShapes = false, bool onlyFades = false)
    {
        Silhouette[] mine = [.. from.Cast<Silhouette>()];
        Silhouette[] its = [.. to.Cast<Silhouette>()];

        _traveling = onlyFades ? [] : FindTraveling(LettersOf(mine), LettersOf(its), mine.Length == its.Length);
        _leaving = FindCompanies(mine, [.. _traveling.Select(it => it.From)], areOnShapes);
        _coming = FindCompanies(its, [.. _traveling.Select(it => it.To)], areOnShapes);
    }

    public override IEnumerable<PieceOnTheWay> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        Silhouette[] mine = [.. from.Cast<Silhouette>()];
        Silhouette[] its = [.. to.Cast<Silhouette>()];

        foreach (var it in _leaving)
            yield return new PieceOnTheWay(it.Text, PartnerOf(it.Text, mine, its), Fade(it, mine, its, fraction));
        foreach (var it in _coming)
            yield return new PieceOnTheWay(PartnerOf(it.Text, its, mine), it.Text, Fade(it, its, mine, 1 - fraction));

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
            var place = company.Leader is { } leader
                ? FindMove(_traveling[leader], isFirst: side == mine).After(own.Place)
                : Similarity.Lerp(own.Place, other[PartnerOf(company.Text, side, other)].Place, distance);

            return (own.Only(company.Letters) with { Place = place }).Faded(FadeAcross.Leaving(distance));
        }

        // what takes a letter from its place in the first or the second text to where it is now
        Similarity FindMove(Traveler it, bool isFirst)
        {
            var (a, b) = (mine[it.From.Text], its[it.To.Text]);
            var (offset, next) = (a.Parts[it.From.Number].Offset, b.Parts[it.To.Number].Offset);
            var spot = Point.Lerp(a.Place.Map(offset), b.Place.Map(next), fraction);
            var now = Similarity.Lerp(a.Place, b.Place, fraction);

            return isFirst ? a.Place.To(now, offset, spot) : b.Place.To(now, next, spot);
        }
    }

    /// <summary>The text on the other side that has the place of one: the middle one if there are several.</summary>
    private static int PartnerOf(int number, Silhouette[] side, Silhouette[] other) =>
        (2 * number + 1) * other.Length / (2 * side.Length);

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

    private static Letter[] LettersOf(Silhouette[] texts) =>
        [.. texts.SelectMany((text, number) => LettersOf(text, number))];

    private static IEnumerable<Letter> LettersOf(Silhouette text, int number) =>
        text.Parts.Select((part, k) => new Letter(number, k, part, text.WordOf[k]));

    /// <summary>
    /// The letters that both sides have. A text that is left without any of them may say the same as one that has some:
    /// if one card with a word turns into three with that word, it comes out of the same letters three times.
    /// </summary>
    private static Traveler[] FindTraveling(Letter[] from, Letter[] to, bool areAsMany)
    {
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

        static IEnumerable<Letter[]> TextsWithout(Letter[] side, Letter[] traveling) => side
            .GroupBy(it => it.Text)
            .Where(text => !traveling.Any(it => it.Text == text.Key))
            .Select(text => text.ToArray());
    }

    /// <summary>
    /// The letters that fade, by which traveling one they go along with: one of the same word or, if there is none, the
    /// one closest to the word. A word stays together.
    /// </summary>
    private static Company[] FindCompanies(Silhouette[] side, Letter[] traveling, bool areOnShapes)
    {
        var done = traveling.Select(it => (it.Text, it.Number)).ToHashSet();

        return [.. side.SelectMany((text, number) => FindAllOf(number, LettersOf(text, number)))];

        IEnumerable<Company> FindAllOf(int text, IEnumerable<Letter> letters)
        {
            // a word on a card of its own does not go along with the word on another one
            int[] leaders =
                [.. Enumerable.Range(0, traveling.Length).Where(k => !areOnShapes || traveling[k].Text == text)];
            var words = letters.Where(it => !done.Contains((it.Text, it.Number))).ToLookup(it => it.Word);
            if (words.Count == 0 || leaders.Length == 0)
                return [new Company(text, [.. words.SelectMany(word => word).Select(it => it.Number)], Leader: null)];

            return words.GroupBy(
                word => leaders.MinBy(
                    k => (!traveling[k].IsInWordOf(word.First()), word.Min(DistanceTo(traveling[k])))),
                (leader, all) => new Company(text, [.. all.SelectMany(word => word).Select(it => it.Number)], leader));
        }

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
            (areAsMany && it.From.Text == it.To.Text
                && (it.To.Outline.Offset - it.From.Outline.Offset).Length < Nearby)
            || (IsHalfOfWord(it.From, run.Select(pair => pair.From), from)
                && IsHalfOfWord(it.To, run.Select(pair => pair.To), to));

        static bool IsHalfOfWord(Letter letter, IEnumerable<Letter> run, Letter[] all) =>
            2 * run.Count(letter.IsInWordOf) >= all.Count(letter.IsInWordOf);
    }

    /// <summary>A letter that both sides have. It can be one of several copies on either.</summary>
    private readonly record struct Traveler(Letter From, Letter To, OverlappingCopy OfFrom, OverlappingCopy OfTo);

    /// <summary>Letters of one text that fade, and the number of the traveler that they go along with.</summary>
    private sealed record Company(int Text, IReadOnlyList<int> Letters, int? Leader);

    /// <summary>
    /// A letter of one of several texts, by its number in that. The same letter has the same lines wherever it is.
    /// </summary>
    private readonly record struct Letter(int Text, int Number, Outline Outline, int Word)
    {
        public bool IsSameAs(Letter other) => ReferenceEquals(Outline.Lines, other.Outline.Lines);

        public bool IsInWordOf(Letter other) => (Text, Word) == (other.Text, other.Word);
    }
}

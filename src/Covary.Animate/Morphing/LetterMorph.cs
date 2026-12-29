using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns words into other words. Letters that both have in the same order go to their new places. The others fade, and
/// go along with their text to where the other one is.
/// </summary>
internal sealed class LetterMorph : PartialMorph
{
    // in lines of text. A letter does not cross others on such a short way
    private const double Nearby = 0.1;

    private readonly (Letter From, Letter To)[] _traveling;

    /// <summary>Between one or several texts and others. All pieces have to be silhouettes.</summary>
    public LetterMorph(IReadOnlyList<Piece> from, IReadOnlyList<Piece> to) =>
        _traveling = [.. FindRuns(LettersOf(from), LettersOf(to)).SelectMany(run => run)];

    private LetterMorph() => _traveling = [];

    /// <summary>One in which all letters fade, whatever the texts say.</summary>
    public static LetterMorph OnlyFading { get; } = new();

    /// <summary>Whether letters go to one of the second texts, by its number.</summary>
    public bool HasAnyTo(int text) => _traveling.Any(it => it.To.Text == text);

    /// <summary>Whether letters come from one of the first texts, by its number.</summary>
    public bool HasAnyFrom(int text) => _traveling.Any(it => it.From.Text == text);

    public override IEnumerable<(int To, Piece Piece)> At(
        IReadOnlyList<Piece> from, IReadOnlyList<Piece> to, double fraction)
    {
        Silhouette[] mine = [.. from.Cast<Silhouette>()];
        Silhouette[] its = [.. to.Cast<Silhouette>()];

        for (var k = 0; k < mine.Length; k++)
        {
            var place = Similarity.Lerp(mine[k].Place, its[PartnerOf(k, mine, its)].Place, fraction);
            var rest = WithoutTraveling(mine[k], k, it => it.From) with { Place = place };

            // with the last text that comes out of this one, or the shape under that one would hide it
            yield return (((k + 1) * its.Length - 1) / mine.Length, rest.Faded(FadeAcross.Leaving(fraction)));
        }

        for (var k = 0; k < its.Length; k++)
        {
            var place = Similarity.Lerp(mine[PartnerOf(k, its, mine)].Place, its[k].Place, fraction);
            var rest = WithoutTraveling(its[k], k, it => it.To) with { Place = place };
            yield return (k, rest.Faded(FadeAcross.Coming(fraction)));
        }

        foreach (var together in _traveling.GroupBy(it => (it.From.Text, To: it.To.Text)))
        {
            var (a, b) = (mine[together.Key.Text], its[together.Key.To]);
            yield return (together.Key.To, Carry(a, b, together, fraction));
        }
    }

    /// <summary>The text on the other side that has the place of one: the middle one if there are several.</summary>
    private static int PartnerOf(int number, Silhouette[] side, Silhouette[] other) =>
        (2 * number + 1) * other.Length / (2 * side.Length);

    /// <summary>What is left of a text without the letters that go from the first texts to the second.</summary>
    private Silhouette WithoutTraveling(Silhouette text, int number, Func<(Letter From, Letter To), Letter> side) =>
        text.Without(_traveling.Select(side).Where(it => it.Text == number).Select(it => it.Number).ToHashSet());

    /// <summary>The letters that go from one text to another, on their way.</summary>
    private static Silhouette Carry(
        Silhouette a, Silhouette b, IEnumerable<(Letter From, Letter To)> letters, double fraction)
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

    /// <summary>In the order in which they are read, also if words have been taken out of a text.</summary>
    private static Letter[] LettersOf(IReadOnlyList<Piece> texts)
    {
        Silhouette[] all = [.. texts.Cast<Silhouette>()];

        return
        [
            .. all.SelectMany((text, number) => text.Parts.Select((part, k) => (
                    Letter: new Letter(number, k, part, text.WordOf[k]),
                    Whole: text.InWhole is { } its
                        ? Array.FindIndex(all, it => it.InWhole?.Whole == its.Whole)
                        : number,
                    Place: text.InWhole?.Numbers[k] ?? k)))
                .OrderBy(it => (it.Whole, it.Place))
                .Select(it => it.Letter),
        ];
    }

    /// <summary>
    /// The longest common subsequence of both texts, in runs of letters that are side by side in both. A few letters
    /// out of a long word are left out unless they stay where they are, as they would only cross the others.
    /// </summary>
    private static IEnumerable<(Letter From, Letter To)[]> FindRuns(Letter[] from, Letter[] to)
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

            if (IsWorthIt(run)) yield return [.. run];
            run.Clear();
            if (best[i + 1, k] == best[i, k]) i++;
            else k++;
        }

        if (IsWorthIt(run)) yield return [.. run];

        int GoOn(int i, int k) => paired[i + 1, k + 1] > 0 ? paired[i + 1, k + 1] + 1 : 0;

        // the % of 91% and 94% stays where it is, and "arriv" goes from arriving to arrived, but not "ve" from five to
        // curve
        bool IsWorthIt(IReadOnlyCollection<(Letter From, Letter To)> run) => run.Any(it =>
            (it.To.Outline.Offset - it.From.Outline.Offset).Length < Nearby
            || (IsHalfOfWord(it.From, run.Select(pair => pair.From), from)
                && IsHalfOfWord(it.To, run.Select(pair => pair.To), to)));

        static bool IsHalfOfWord(Letter letter, IEnumerable<Letter> run, Letter[] all) =>
            2 * run.Count(letter.IsInWordOf) >= all.Count(letter.IsInWordOf);
    }

    /// <summary>
    /// A letter of one of several texts, by its number in that. The same letter has the same lines wherever it is.
    /// </summary>
    private readonly record struct Letter(int Text, int Number, Outline Outline, int Word)
    {
        public bool IsSameAs(Letter other) => ReferenceEquals(Outline.Lines, other.Outline.Lines);

        public bool IsInWordOf(Letter other) => (Text, Word) == (other.Text, other.Word);
    }
}

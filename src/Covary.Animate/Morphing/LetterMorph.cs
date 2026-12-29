using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Morphing;

/// <summary>
/// Turns words into other words. Letters that both have in the same order go to their new places. The others fade where
/// they are.
/// </summary>
internal sealed class LetterMorph : PartialMorph
{
    private readonly (Letter From, Letter To)[] _traveling;

    /// <summary>Between one or several texts and others. All pieces have to be silhouettes.</summary>
    public LetterMorph(IReadOnlyList<Piece> from, IReadOnlyList<Piece> to) =>
        _traveling = [.. FindRuns(LettersOf(from), LettersOf(to)).SelectMany(run => run)];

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
            var rest = WithoutTraveling(mine[k], k, it => it.From);
            yield return (k * its.Length / mine.Length, rest.Faded(FadeAcross.Leaving(fraction)));
        }

        for (var k = 0; k < its.Length; k++)
        {
            var rest = WithoutTraveling(its[k], k, it => it.To);
            yield return (k, rest.Faded(FadeAcross.Coming(fraction)));
        }

        foreach (var together in _traveling.GroupBy(it => (it.From.Text, To: it.To.Text)))
        {
            var (a, b) = (mine[together.Key.Text], its[together.Key.To]);
            yield return (together.Key.To, Carry(a, b, together, fraction));
        }
    }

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

    private static Letter[] LettersOf(IReadOnlyList<Piece> texts) =>
    [
        .. texts.Cast<Silhouette>().SelectMany((text, number) =>
            text.Parts.Select((part, k) => new Letter(number, k, part.Lines, text.WordOf[k]))),
    ];

    /// <summary>
    /// The longest common subsequence of both texts, in runs of letters that are side by side in both. A single letter
    /// out of a long word is left out, as it would only cross the others.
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

        // the 0 of 10 and 20 stays where it is, and the t of matrix does not go to vector
        bool IsWorthIt(IReadOnlyList<(Letter From, Letter To)> run) => run.Count > 1
            || (run is [var (a, b)] && (IsHalfOfWord(a, from) || IsHalfOfWord(b, to)));

        static bool IsHalfOfWord(Letter letter, Letter[] all) =>
            all.Count(other => (other.Text, other.Word) == (letter.Text, letter.Word)) <= 2;
    }

    /// <summary>
    /// A letter of one of several texts, by its number in that. The same letter has the same lines wherever it is.
    /// </summary>
    private readonly record struct Letter(int Text, int Number, IReadOnlyList<IReadOnlyList<Bezier>> Lines, int Word)
    {
        public bool IsSameAs(Letter other) => ReferenceEquals(Lines, other.Lines);
    }
}

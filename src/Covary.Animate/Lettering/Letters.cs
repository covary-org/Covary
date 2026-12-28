using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Covary.Animate.Geometry;

namespace Covary.Animate.Lettering;

/// <summary>
/// The letters of Inter as outlines, so that a text looks the same on every computer. They are read once, when the
/// first text is made. The files with them were written by make_letters.py.
/// </summary>
internal static class Letters
{
    // in units of the font, from the baseline, and as the font itself says
    private const double TopOfLine = 1984;
    private const double BottomOfLine = -494;
    private const double LineHeight = TopOfLine - BottomOfLine;
    private const double MiddleOfLine = (TopOfLine + BottomOfLine) / 2;

    private static readonly Lazy<Dictionary<Rune, Letter>> All =
        new(() => ReadLines("letters.txt").Select(ReadLetter).ToDictionary());

    private static readonly Lazy<KerningRule[]> Kerning = new(() => [.. ReadLines("kerning.txt").Select(ReadRule)]);

    // the pairs that have come up, as a word that counts is set again for each picture and there are hundreds of rules
    private static readonly ConcurrentDictionary<(Rune, Rune), double> KnownPairs = [];

    /// <summary>Throws if there is no outline for one of the letters.</summary>
    public static void Check(string text, string name)
    {
        foreach (var letter in text.EnumerateRunes())
        {
            if (All.Value.ContainsKey(letter)) continue;

            // a control character cannot be shown, and an accent alone would go on the quote before it
            var isVisible = !Rune.IsControl(letter) && Rune.GetUnicodeCategory(letter)
                is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format or UnicodeCategory.Surrogate);
            throw new ArgumentException(
                $"There is no outline for {(isVisible ? $"'{letter}' " : "")}(U+{letter.Value:X4}). There are those of "
                + "Latin, Greek and Cyrillic letters, digits, arrows, currencies and many signs of mathematics",
                name);
        }
    }

    /// <summary>The letter, which has to be one that Check lets through.</summary>
    public static Letter Find(Rune letter) => All.Value[letter];

    /// <summary>
    /// How much further the second letter of a pair starts than the width of the first says. It is below 0 for a pair
    /// such as To, which would seem to have a gap.
    /// </summary>
    public static double KerningOf(Rune first, Rune second) =>
        KnownPairs.GetOrAdd((first, second), pair => FindKerning(pair.Item1, pair.Item2));

    private static double FindKerning(Rune first, Rune second)
    {
        foreach (var rule in Kerning.Value)
        {
            if (rule.First.Contains(first) && rule.Second.Contains(second)) return rule.Shift;
        }

        return 0;
    }

    // such as 006C 555 366 1490,186 1490,186 0,366 0
    private static KeyValuePair<Rune, Letter> ReadLetter(string line)
    {
        var parts = line.Split(' ', count: 3);
        var letter = new Rune(int.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        var outline = parts.Length == 3 ? parts[2].Split(';').Select(ReadClosedLine) : [];

        return new(letter, new Letter(Number(parts[1]) / LineHeight, new Outline([.. outline])));
    }

    private static IReadOnlyList<Bezier> ReadClosedLine(string line)
    {
        Point[][] steps = [.. line.Split(',').Select(ReadPoints)];
        var start = steps[0][0];

        var (curves, last) = (new List<Bezier>(), start);
        foreach (var step in steps.Skip(1))
        {
            curves.Add(step is [var control1, var control2, var to]
                ? new Bezier(last, control1, control2, to)
                : Bezier.Straight(last, step[0]));
            last = step[^1];
        }

        if (last != start) curves.Add(Bezier.Straight(last, start));

        return curves;
    }

    private static Point[] ReadPoints(string step) =>
    [
        .. step.Split(' ').Select(Number).Chunk(2)
            .Select(point => new Point(point[0] / LineHeight, (point[1] - MiddleOfLine) / LineHeight))
    ];

    // such as -168 "' ,.
    private static KerningRule ReadRule(string line)
    {
        var parts = line.Split(' ');

        return new KerningRule(Number(parts[0]) / LineHeight, ReadSet(parts[1]), ReadSet(parts[2]));
    }

    private static HashSet<Rune> ReadSet(string letters) => [.. letters.EnumerateRunes()];

    private static IEnumerable<string> ReadLines(string file)
    {
        using var stream = typeof(Letters).Assembly.GetManifestResourceStream(file)!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (!line.StartsWith("# ", StringComparison.Ordinal)) yield return line;
        }
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>One of the first letters, followed by one of the second, starts this much further on.</summary>
    private sealed record KerningRule(double Shift, HashSet<Rune> First, HashSet<Rune> Second);
}

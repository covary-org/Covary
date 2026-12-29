using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Covary.Animate.Geometry;

namespace Covary.Animate.Lettering;

/// <summary>
/// The letters of a font as outlines, so that a text looks the same on every computer. They are read once, when the
/// first text in that font is made. The files with them were written by make_letters.py.
/// </summary>
internal sealed class Letters
{
    // as Inter itself says. With the same for every font, their lines and their capitals are equally high
    private const double LinePerCapital = 2478.0 / 1490;

    private static readonly Letters Regular = new("regular", heightOfCapital: 1490, isKerned: true);
    private static readonly Letters Bold = new("bold", heightOfCapital: 1490, isKerned: true);
    private static readonly Letters Code = new("code", heightOfCapital: 730, isKerned: false);

    // in units of the font, from the baseline
    private readonly double _lineHeight;
    private readonly double _middleOfLine;

    private readonly Lazy<Dictionary<Rune, Letter>> _all;
    private readonly Lazy<KerningRule[]> _kerning;

    // the pairs that have come up, as a word that counts is set again for each picture and there are hundreds of rules
    private readonly ConcurrentDictionary<(Rune, Rune), double> _knownPairs = [];

    private Letters(string file, double heightOfCapital, bool isKerned)
    {
        _lineHeight = LinePerCapital * heightOfCapital;
        _middleOfLine = heightOfCapital / 2;
        _all = new(() => ReadLines($"{file}.txt").Select(ReadLetter).ToDictionary());
        _kerning = new(() => isKerned ? [.. ReadLines($"{file}-kerning.txt").Select(ReadRule)] : []);
    }

    public static Letters Of(Font font) => font switch
    {
        Font.Regular => Regular,
        Font.Bold => Bold,
        Font.Code => Code,
        _ => throw new ArgumentOutOfRangeException(nameof(font), font, "There is no such font"),
    };

    /// <summary>Throws if there is no outline for one of the letters.</summary>
    public void Check(string text, string name)
    {
        foreach (var letter in text.EnumerateRunes())
        {
            if (_all.Value.ContainsKey(letter)) continue;

            // a control character cannot be shown, and an accent alone would go on the quote before it
            var isVisible = !Rune.IsControl(letter) && Rune.GetUnicodeCategory(letter)
                is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format or UnicodeCategory.Surrogate);

            // such as the Arabic one, which the author of a film may never see
            var isDecimalPoint = letter.ToString() == CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
            throw new ArgumentException(
                $"There is no outline for {(isVisible ? $"'{letter}' " : "")}(U+{letter.Value:X4}). " + (isDecimalPoint
                    ? "This computer writes it in numbers. For a point, begin the script with "
                        + "CultureInfo.CurrentCulture = CultureInfo.InvariantCulture"
                    : "There are those of Latin, Greek and Cyrillic letters, digits, arrows, currencies and many signs "
                        + "of mathematics"),
                name);
        }
    }

    /// <summary>The letter, which has to be one that Check lets through.</summary>
    public Letter Find(Rune letter) => _all.Value[letter];

    /// <summary>
    /// How much further the second letter of a pair starts than the width of the first says. It is below 0 for a pair
    /// such as To, which would seem to have a gap.
    /// </summary>
    public double KerningOf(Rune first, Rune second) =>
        _knownPairs.GetOrAdd((first, second), pair => FindKerning(pair.Item1, pair.Item2));

    private double FindKerning(Rune first, Rune second)
    {
        foreach (var rule in _kerning.Value)
        {
            if (rule.First.Contains(first) && rule.Second.Contains(second)) return rule.Shift;
        }

        return 0;
    }

    // such as 006C 555 366 1490,186 1490,186 0,366 0
    private KeyValuePair<Rune, Letter> ReadLetter(string line)
    {
        var parts = line.Split(' ', count: 3);
        var letter = new Rune(int.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        var outline = parts.Length == 3 ? parts[2].Split(';').Select(ReadClosedLine) : [];

        return new(letter, new Letter(Number(parts[1]) / _lineHeight, new Outline([.. outline])));
    }

    private IReadOnlyList<Bezier> ReadClosedLine(string line)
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

    private Point[] ReadPoints(string step) =>
    [
        .. step.Split(' ').Select(Number).Chunk(2)
            .Select(point => new Point(point[0] / _lineHeight, (point[1] - _middleOfLine) / _lineHeight))
    ];

    // such as -168 "' ,.
    private KerningRule ReadRule(string line)
    {
        var parts = line.Split(' ');

        return new KerningRule(Number(parts[0]) / _lineHeight, ReadSet(parts[1]), ReadSet(parts[2]));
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

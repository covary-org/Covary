using System.Globalization;

namespace Covary.Typesetting.Tests.RealTex;

/// <summary>
/// Compares each formula of formulas.txt with what LuaLaTeX made of it, with the same font. measure_tex.py wrote its
/// numbers to measured.txt, so no test needs TeX.
/// </summary>
public class RealTexTests
{
    // one and a half units of the font, whose own measurements are whole numbers of them. TeX rounds each space to
    // 1/65536 point, and the letters of its text fonts have widths such as 27.78 where the math font has 28. Along a
    // formula that adds up to one unit at most. A forgotten slant, the smallest mistake there is, is 4 to 90 units
    private const double Tolerance = 0.0015;

    private static readonly Dictionary<string, string> Formulas = ReadLines("formulas.txt")
        .Select(line => line.Split('\t')).ToDictionary(columns => columns[0], columns => columns[1]);

    private static readonly Dictionary<string, Measured> FromTex = ReadMeasured();

    public static IEnumerable<TheoryDataRow<string>> Keys =>
        Formulas.Keys.Select(key => new TheoryDataRow<string>(key));

    [Theory]
    [MemberData(nameof(Keys))]
    public void Marks_AreWhereTexPutsThem(string key)
    {
        var (tex, formula) = (FromTex[key], new Formula(Formulas[key]));

        AssertNear(tex.Size, [formula.Width, formula.Height, formula.Depth], "The size");

        // each glyph of TeX takes the nearest one of ours that is the same, and none may be left on either side
        var left = formula.Marks.Where(mark => mark.Character is not null).ToList();
        foreach (var glyph in tex.Glyphs)
        {
            var same = left.Where(mark => IsSame(glyph, mark))
                .MinBy(mark => Math.Abs(mark.X - glyph.X) + Math.Abs(mark.Y - glyph.Y));
            Assert.True(same is not null, $"There is no {char.ConvertFromUtf32(glyph.Character)} at {glyph.X}");
            AssertNear(
                [glyph.X, glyph.Y, glyph.Size],
                [same.X, same.Y, same.Size],
                $"{char.ConvertFromUtf32(glyph.Character)} (x, y, size)");
            left.Remove(same);
        }

        Assert.Empty(left);

        var bars = formula.Marks.Where(mark => mark.Character is null).Select(Corner).Order(Comparer).ToArray();
        Assert.Equal(tex.Bars.Count, bars.Length);
        foreach (var (theirs, ours) in tex.Bars.Order(Comparer).Zip(bars))
            AssertNear(theirs, ours, "A bar (x, y, width, height)");
    }

    // a word is in a text font, whose glyphs have other numbers, so there the character has to do
    private static bool IsSame(Glyph glyph, Mark mark) =>
        glyph.Number is { } number ? number == mark.GlyphNumber : glyph.Character == mark.Character!.Value.Value;

    private static double[] Corner(Mark bar)
    {
        var (from, to) = (bar.Outline[0][0].From, bar.Outline[0][2].From);

        return [bar.X + from.X, bar.Y + from.Y, to.X - from.X, to.Y - from.Y];
    }

    // bars from the left, and from the bottom up if they begin at the same place, give or take rounding
    private static Comparer<double[]> Comparer { get; } = Comparer<double[]>.Create((a, b) =>
        Math.Abs(a[0] - b[0]) > Tolerance ? a[0].CompareTo(b[0]) : a[1].CompareTo(b[1]));

    private static void AssertNear(double[] expected, double[] actual, string what) => Assert.True(
        expected.Zip(actual).All(pair => Math.Abs(pair.First - pair.Second) <= Tolerance),
        $"{what} should be {string.Join(", ", expected)} as in TeX, and is {string.Join(", ", actual)}");

    private sealed record Glyph(int Character, int? Number, double X, double Y, double Size);

    private sealed record Measured(double[] Size, List<Glyph> Glyphs, List<double[]> Bars);

    private static Dictionary<string, Measured> ReadMeasured()
    {
        var all = new Dictionary<string, Measured>();
        var current = new Measured([], [], []);
        foreach (var words in ReadLines("measured.txt").Select(line => line.Split(' ')))
        {
            switch (words[0])
            {
                case "formula":
                    current = new Measured(Numbers(words[2..]), [], []);
                    all.Add(words[1], current);
                    break;
                case "glyph":
                    var place = Numbers(words[3..]);
                    current.Glyphs.Add(new Glyph(
                        int.Parse(words[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                        words[2] == "-" ? null : int.Parse(words[2], CultureInfo.InvariantCulture),
                        place[0], place[1], place[2]));
                    break;
                default:
                    current.Bars.Add(Numbers(words[1..]));
                    break;
            }
        }

        return all;
    }

    private static double[] Numbers(string[] words) =>
        [.. words.Select(word => double.Parse(word, CultureInfo.InvariantCulture))];

    private static IEnumerable<string> ReadLines(string file) =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, "RealTex", file))
            .Where(line => line != "" && !line.StartsWith('#'));
}

using System.Text;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;

namespace Covary.Animate.Tests.Lettering;

public class LettersTests
{
    // a line is 1 high here, and 2478 units high in the font
    private const double Unit = 1 / 2478.0;

    [Fact]
    public void Find_OfAStraightLetter_HasTheCornersOfTheFont()
    {
        // an l is a bar from x = 158 to 338 and from the baseline to 1490. The middle of the line is at 745
        var letter = Letters.Find(new Rune('l'));

        Assert.Equal(496 * Unit, letter.Width, 1e-15);
        var bar = Assert.Single(letter.Outline.Lines);
        Assert.All(bar, side => Assert.True(side.IsStraight));
        Near.Equal(
            [(338 * Unit, 745 * Unit), (158 * Unit, 745 * Unit), (158 * Unit, -745 * Unit), (338 * Unit, -745 * Unit)],
            [.. bar.Select(side => side.From)]);
        Assert.Equal(bar[0].From, bar[^1].To);
    }

    [Theory]
    [InlineData('l', 0)]
    [InlineData('o', 1)]
    [InlineData('A', 1)]
    [InlineData('8', 2)]
    [InlineData('\u03A6', 2)] // Phi
    [InlineData('i', 0)] // its dot is a second line, and not a hole
    public void Find_OfALetterWithHoles_HasTheirLinesTheOtherWayRound(char letter, int holes)
    {
        double[] areas = [.. Letters.Find(new Rune(letter)).Outline.Lines.Select(SignedArea)];
        var outer = areas.MaxBy(Math.Abs);

        Assert.Equal(holes, areas.Count(area => Math.Sign(area) != Math.Sign(outer)));
    }

    [Fact]
    public void Find_OfDigits_GivesAllTheSameWidth()
    {
        // otherwise a number that counts would shake
        Assert.All("0123456789", digit => Assert.Equal(1328 * Unit, Letters.Find(new Rune(digit)).Width, 1e-15));
        Assert.All("0123456789", digit => Assert.Equal(0, Letters.KerningOf(new Rune('T'), new Rune(digit))));
    }

    [Fact]
    public void KerningOf_IsForThatOrderOnly()
    {
        var (t, l) = (new Rune('T'), new Rune('l'));

        Assert.Equal(-160 * Unit, Letters.KerningOf(t, new Rune('o')), 1e-15);
        Assert.Equal(0, Letters.KerningOf(l, l));
    }

    [Theory]
    [InlineData("abc XYZ 019 .,;:!?()[]{}+-*/=<>\"'#%&@$^_`|~\\")]
    [InlineData("\u00E9\u0142\u0151\u0159\u015F\u00DF\u1E9E")] // e acute, l stroke, o with two accents, r caron ...
    [InlineData("\u03B1\u03C9\u0391\u03A9 \u0430\u044F\u0410\u042F\u0456")] // alpha to omega, and Cyrillic a to ya
    [InlineData("\u2211\u220F\u222B\u221A\u221E\u2202\u2248\u2260\u2264\u2265\u2212\u00B1\u00D7\u00F7")] // sum ...
    [InlineData("\u2190\u2192\u21D2\u21D4 \u00B2\u2070\u2079\u2080\u2089 \u20AC\u00A3")] // arrows, raised digits ...
    [InlineData("")]
    public void Check_WhenEveryLetterIsThere_LetsItThrough(string text) => Letters.Check(text, nameof(text));

    [Theory]
    [InlineData("the \u2207 of f", "'\u2207' (U+2207)")] // the sign of the gradient
    [InlineData("x \u2208 A", "'\u2208' (U+2208)")] // is in
    [InlineData("\u2200x", "'\u2200' (U+2200)")] // for all
    [InlineData("\u2203x", "'\u2203' (U+2203)")] // there exists
    [InlineData("\u65E5", "'\u65E5' (U+65E5)")]
    [InlineData("ok \U0001F600", "'\U0001F600' (U+1F600)")] // an emoji, which is two chars
    [InlineData("a\tb", "for (U+0009)")]
    [InlineData("e\u0301", "for (U+0301)")] // an accent on its own
    public void Check_WhenALetterIsNot_NamesIt(string text, string named)
    {
        var error = Assert.Throws<ArgumentException>(() => Letters.Check(text, nameof(text)));

        Assert.Contains(named, error.Message);
        Assert.Equal("text", error.ParamName);
    }

    /// <summary>By the shoelace formula, and below 0 if the line goes clockwise.</summary>
    private static double SignedArea(IReadOnlyList<Bezier> line) =>
        line.Sum(curve => curve.From.Cross(curve.To).Z) / 2;
}

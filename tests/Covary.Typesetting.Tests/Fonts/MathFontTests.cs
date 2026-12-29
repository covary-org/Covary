using Covary.Typesetting.Fonts;

namespace Covary.Typesetting.Tests.Fonts;

public class MathFontTests
{
    private static MathFont Font => MathFont.Shared;

    [Fact]
    public void Constants_AreAllInTheFile()
    {
        foreach (var constant in Enum.GetValues<MathConstant>()) Assert.NotEqual(0, Font[constant]);

        // percentages are fractions of 1, and lengths are in em
        Assert.Equal(0.7, Font[MathConstant.ScriptPercentScaleDown], 12);
        Assert.Equal(0.25, Font[MathConstant.AxisHeight], 12);
    }

    [Fact]
    public void Find_GivesTheMeasurementsOfTheFont()
    {
        // f in the original font: 490 units wide, a slant of 90, and from 205 below the baseline to 705 above
        var f = Font.Find(0x1D453);

        Assert.Equal([0.490, 0.090, 0.705, 0.205], [f.Width, f.ItalicCorrection, f.Height, f.Depth]);
    }

    [Fact]
    public void Find_WhenInAScript_GivesAWiderShape()
    {
        var (normal, script, scriptOfScript) = (Font.Find('1'), Font.Find('1', 1), Font.Find('1', 2));

        Assert.True(normal.Width < script.Width && script.Width < scriptOfScript.Width);
        Assert.Same(scriptOfScript, Font.Find('1', 3));
    }

    [Fact]
    public void Heights_OfABracket_GoFromTheSmallestUp()
    {
        double[] heights = [.. Font.Heights('(').Select(glyph => glyph.Height + glyph.Depth)];

        Assert.Equal(8, heights.Length);
        Assert.Equal(heights.Order(), heights);
        Assert.Contains(Font.TallParts('(')!, part => part.Repeats);
    }

    [Fact]
    public void Outline_StaysInsideTheEdgesOfItsGlyph()
    {
        // the edges are in the file, and the outline is a list of steps, so a lost step would show here
        foreach (var letter in "agQ&8(\u221a\u2211\u222b\u2192")
        {
            var glyph = Font.Find(letter);
            var points = glyph.Outline.SelectMany(line => line).Select(curve => curve.From).ToArray();

            Assert.Equal(glyph.Height, points.Max(point => point.Y), 9);
            Assert.Equal(glyph.Depth, -points.Min(point => point.Y), 9);
            Assert.Equal(glyph.InkWidth, points.Max(point => point.X) - points.Min(point => point.X), 9);
        }
    }

    [Theory]
    [InlineData('V', 'a', -0.083)]
    [InlineData('A', 'V', -0.111)]
    [InlineData('n', 'n', 0)]
    public void Kerning_BringsSlantedLettersTogether(char first, char second, double expected) =>
        Assert.Equal(expected, Font.Kerning(first, second));
}

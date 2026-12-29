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
    public void Outline_OfAFullStop_IsFourQuartersOfACircle()
    {
        // the points of the original font, in thousandths of an em, from its right edge upwards
        CubicBezier Quarter(params int[] points) => new(
            (points[0] / 1000.0, points[1] / 1000.0), (points[2] / 1000.0, points[3] / 1000.0),
            (points[4] / 1000.0, points[5] / 1000.0), (points[6] / 1000.0, points[7] / 1000.0));

        CubicBezier[] expected =
        [
            Quarter(192, 53, 192, 82, 168, 106, 139, 106),
            Quarter(139, 106, 110, 106, 86, 82, 86, 53),
            Quarter(86, 53, 86, 24, 110, 0, 139, 0),
            Quarter(139, 0, 168, 0, 192, 24, 192, 53),
        ];
        Assert.Equal(expected, Assert.Single(Font.Find('.').Outline));
    }

    [Theory] // the left and the right edge of each, in thousandths of an em, are from the original font
    [InlineData('a', 32, 483)]
    [InlineData('g', 28, 485)]
    [InlineData('Q', 56, 727)]
    [InlineData('&', 42, 727)]
    [InlineData('8', 42, 457)]
    [InlineData('(', 101, 332)]
    [InlineData('\u221a', 73, 853)]
    [InlineData('\u2211', 56, 999)]
    [InlineData('\u222b', 56, 609)]
    [InlineData('\u2192', 58, 943)]
    public void Outline_ReachesTheEdgesOfItsGlyph(char letter, int left, int right)
    {
        // an outline is a list of steps, so a lost one would show here
        var glyph = Font.Find(letter);
        var points = glyph.Outline.SelectMany(line => line).Select(curve => curve.From).ToArray();

        Assert.Equal(glyph.Height, points.Max(point => point.Y), 9);
        Assert.Equal(glyph.Depth, -points.Min(point => point.Y), 9);
        Assert.Equal(left / 1000.0, points.Min(point => point.X), 9);
        Assert.Equal(right / 1000.0, points.Max(point => point.X), 9);
    }

    [Theory]
    [InlineData('V', 'a', -0.083)]
    [InlineData('A', 'V', -0.111)]
    [InlineData('n', 'n', 0)]
    public void Kerning_BringsSlantedLettersTogether(char first, char second, double expected) =>
        Assert.Equal(expected, Font.Kerning(first, second));
}

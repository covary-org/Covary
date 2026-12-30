using System.Globalization;
using Covary.Animate.Lettering;

namespace Covary.Animate.Tests.Lettering;

public class TypesettingTests
{
    // a line is 1 high here, and 2478 units high in the font
    private const double Unit = 1 / 2478.0;

    [Theory]
    [InlineData("fox", 2998)]
    [InlineData("Tower", 5957)]
    [InlineData("AVAVA", 6505)]
    [InlineData("To, be", 6004)]
    [InlineData("Yacht & Co.", 11231)]
    [InlineData("\u0141T\u0107", 3353)] // L stroke, T, c acute
    [InlineData("\u03A4\u0391\u03A5 \u03B3\u03BF", 6755)] // Greek: Tau, Alpha, Upsilon, a space, gamma, omicron
    [InlineData("\u0413\u0442\u043E \u00AB\u0414\u0430\u00BB", 8914)] // Cyrillic, with two of its words in quotes
    public void Set_OfAWord_IsAsWideAsInABrowser(string text, double width)
    {
        // measured in Chrome with the same font at a size of 2048
        var typesetting = Typesetting.Set(text, anchor: null);

        Assert.Equal(width * Unit, typesetting.Box.Width, 1e-12);
        Assert.Equal(1, typesetting.Box.Height);
    }

    [Theory]
    [InlineData(null, -0.5, -1.5)]
    [InlineData(Side.Left, 0, -1.5)]
    [InlineData(Side.Right, -1, -1.5)]
    [InlineData(Side.Above, -0.5, -3)]
    [InlineData(Side.Below, -0.5, 0)]
    public void Set_WhenHeldAtASide_HasTheMiddleOfItAtZero(Side? anchor, double leftPerWidth, double bottom)
    {
        var box = Typesetting.Set("one\ntwo\nthree", anchor).Box;

        Assert.Equal(leftPerWidth * box.Width, box.Left, 1e-15);
        Assert.Equal((bottom, bottom + 3), (box.Bottom, box.Top));
    }

    [Theory]
    [InlineData(Side.Left, 0)]
    [InlineData(null, 0.5)]
    [InlineData(Side.Above, 0.5)]
    [InlineData(Side.Right, 1)]
    public void Set_WhenLinesDiffer_AlignsThemWithTheSideTheyAreHeldAt(Side? anchor, double shift)
    {
        // an l has 158 units free on its left, and is 496 wide
        var typesetting = Typesetting.Set("lll\nl", anchor);

        var lines = typesetting.Letters.Select(letter => letter.Map(point => point).Lines[0]).ToArray();
        var left = lines.Select(line => line.Min(curve => curve.From.X)).ToArray();
        var top = lines.Select(line => line.Max(curve => curve.From.Y)).ToArray();

        Assert.Equal(typesetting.Box.Left + 158 * Unit, left[0], 1e-15);
        Assert.Equal(496 * Unit, left[1] - left[0], 1e-15);
        Assert.Equal(shift * 2 * 496 * Unit, left[3] - left[0], 1e-15);
        Assert.Equal(1, top[0] - top[3], 1e-15); // a line lower
    }

    [Fact]
    public void WordOf_IsTheWordOfEachLetterAndEndsWithItsLine() =>
        Assert.Equal([0, 0, 1, 2, 2], Typesetting.Set("ab c\nde", anchor: null).WordOf);

    [Fact]
    public void Set_WhenThereIsNothingToSee_StillTakesRoom()
    {
        var spaces = Typesetting.Set("  ", Side.Left);
        Assert.Empty(spaces.Letters);
        Assert.Equal(2 * 576 * Unit, spaces.Box.Width, 1e-15);

        Assert.Equal(new Box(0, -0.5, 0, 0.5), Typesetting.Set("", anchor: null).Box);
        Assert.Equal(2, Typesetting.Set("a\n", anchor: null).Box.Height);
    }

    [Fact]
    public void Set_WhenTheLineEndIsThatOfWindows_IsTheSame()
    {
        Assert.Equal(Typesetting.Set("one\ntwo", null).Box, Typesetting.Set("one\r\ntwo", null).Box);
    }

    [Fact]
    public void Set_WhenTheComputerMarksTheDirectionOfAMinus_LeavesTheMarkOut()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "he-IL", "ar-SA", "en-GB" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                Assert.Equal(Typesetting.Set("x = -1", null).Box, Typesetting.Set($"x = {-1}", null).Box);

                var text = new Scene().Text((0, 0), $"from {-1} to {-2}");
                Assert.Equal("Part \"-2\"", text["-2"].Kind);
                Assert.Throws<ArgumentException>(() => text["\u200F"]);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        // in Arabic a number can have a decimal point without an outline
        var arabic = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        arabic.NumberFormat.NumberDecimalSeparator = "\u066B";
        try
        {
            CultureInfo.CurrentCulture = arabic;
            var error = Assert.Throws<ArgumentException>(() => Typesetting.Set($"{0.5}", null));
            Assert.Contains("(U+066B). This computer writes it in numbers", error.Message);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        Assert.Equal("ab\nc", Typesetting.Clean("\u200Ea\u200Fb\r\n\u061Cc"));
        new Scene().Axes((0, 1), (0, 1), xLabel: "\u200E-1");
    }

    [Fact]
    public void Set_WhenHeldInside_Throws() =>
        Assert.Contains("Inside", Assert.Throws<ArgumentException>(() => Typesetting.Set("a", Side.Inside)).Message);
}

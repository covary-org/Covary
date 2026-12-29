namespace Covary.Typesetting.Tests.Layout;

/// <summary>
/// The rules of The TeXbook, each worked out by hand from the measurements of the font in formula-glyphs.txt. Those are
/// named here as in the table MATH, and are in em. RealTexTests has whole formulas.
/// </summary>
public class FormulaLayoutTests
{
    private const double AxisHeight = 0.250;
    private const double RuleThickness = 0.040; // of a fraction and of a root

    // widths of glyphs, with their slant
    private const double A = 0.529;
    private const double B = 0.429 + 0.014;
    private const double Plus = 0.778;
    private const double Equal = 0.778;

    private const double Thin = 3 / 18.0;
    private const double Medium = 4 / 18.0;
    private const double Thick = 5 / 18.0;

    [Fact]
    public void Row_HasTheSpacesOfTheClasses()
    {
        var formula = new Formula("a + b = a");

        // a + has a medium space on both sides, and = a thick one
        var places = new[]
        {
            0,
            A + Medium,
            A + Medium + Plus + Medium,
            A + Medium + Plus + Medium + B + Thick,
            A + Medium + Plus + Medium + B + Thick + Equal + Thick,
        };
        AssertNear(places, formula.Marks.Select(mark => mark.X));
        AssertNear([places[^1] + A], [formula.Width]);
    }

    [Theory]
    [InlineData("-a", 0)] // nothing on its left
    [InlineData("a = -a", 0)]
    [InlineData("(-a)", 0)]
    [InlineData("a \\cdot -a", 0)]
    [InlineData("\\sin -a", 0)]
    [InlineData("a - a", Medium)]
    [InlineData("a^2 - a", Medium)]
    [InlineData("(a) - a", Medium)]
    public void Row_WhenAMinusHasNothingOnItsLeft_ItIsASign(string tex, double space)
    {
        var marks = new Formula(tex).Marks;
        var i = marks.Index().Single(pair => pair.Item.Character?.Value == 0x2212).Index;

        const double Minus = 0.778;
        Assert.Equal(space, marks[i + 1].X - marks[i].X - Minus, 9);
    }

    [Fact]
    public void Row_WhenInAScript_HasNoSpaceAroundOperations()
    {
        var formula = new Formula("a^{a+a}");

        // the glyphs of scripts are wider than 0.7 of the others: 0.576 and 0.778 em
        var script = formula.Marks.Skip(1).ToArray();
        Assert.All(script, mark => Assert.Equal(0.7, mark.Size));
        Assert.True(script[1].X - script[0].X < 0.7 * (0.65 + Medium));
    }

    [Fact]
    public void Fraction_HasItsBarOnTheAxisAndItsPartsAtTheirShifts()
    {
        var formula = new Formula(@"\frac{a}{b}");

        var bar = formula.Bar().Edges();
        AssertNear([AxisHeight - RuleThickness / 2, AxisHeight + RuleThickness / 2], [bar.Bottom, bar.Top]);

        const double NumeratorDisplayStyleShiftUp = 0.677;
        const double DenominatorDisplayStyleShiftDown = 0.686;
        AssertNear([NumeratorDisplayStyleShiftUp, -DenominatorDisplayStyleShiftDown],
            [formula.Glyph('a').Y, formula.Glyph('b').Y]);
    }

    [Fact]
    public void Fraction_WhenAPartIsTall_KeepsAGapToTheBar()
    {
        var formula = new Formula(@"\frac{1}{\dfrac{a}{b}}");

        // a is 0.677 + 0.442 above its own baseline, which is too much for the usual shift of 0.686
        var inner = formula.Glyph('a').Edges().Top;
        var outer = formula.Marks.Where(mark => mark.Character is null).MaxBy(mark => mark.Edges().Top)!.Edges();

        const double DenomDisplayStyleGapMin = 0.120;
        Assert.Equal(DenomDisplayStyleGapMin, outer.Bottom - inner, 9);
    }

    [Fact]
    public void Superscript_IsLowerUnderARoot()
    {
        // TeX calls it cramped
        const double SuperscriptShiftUp = 0.363;
        const double SuperscriptShiftUpCramped = 0.289;

        AssertNear([SuperscriptShiftUp], [new Formula("x^2").Glyph('2').Y]);
        AssertNear([SuperscriptShiftUpCramped], [new Formula(@"\sqrt{x^2}").Glyph('2').Y]);
        AssertNear([SuperscriptShiftUpCramped], [new Formula(@"\frac{1}{x^2}").Glyph('2').Y + 0.686]);
    }

    [Fact]
    public void Scripts_WhenTheLetterLeans_StartOnBothSidesOfItsSlant()
    {
        var formula = new Formula("f_1^2");

        // f is 0.490 em wide, and its top leans out by another 0.090
        AssertNear([0.490, 0.580], [formula.Glyph('1').X, formula.Glyph('2').X]);
    }

    [Fact]
    public void Scripts_WhenThereAreTwo_HaveAGapBetweenThem()
    {
        var formula = new Formula("x_b^y");

        const double SubSuperscriptGapMin = 0.160;
        var gap = formula.Glyph('y').Edges().Bottom - formula.Glyph('b').Edges().Top;
        Assert.InRange(gap, SubSuperscriptGapMin - 1e-9, SubSuperscriptGapMin + 0.01);
    }

    [Fact]
    public void Root_HasABarOverAllThatIsInIt()
    {
        var formula = new Formula(@"\sqrt{a + b}");

        var bar = formula.Bar().Edges();
        const double RadicalSign = 0.833;
        AssertNear([RadicalSign, RadicalSign + A + Medium + Plus + Medium + B], [bar.Left, bar.Right]);

        // the sign reaches to the top of its bar
        var sign = formula.Glyph('\u221a').Edges();
        Assert.Equal(bar.Top, sign.Top, 2);

        const double RadicalDisplayStyleVerticalGap = 0.148;
        Assert.True(bar.Bottom - formula.Glyph('b').Edges().Top >= RadicalDisplayStyleVerticalGap - 1e-9);
    }

    [Theory]
    [InlineData(@"\sum_{n}^{k}", true)]
    [InlineData(@"\textstyle \sum_{n}^{k}", false)]
    [InlineData(@"\textstyle \sum\limits_{n}^{k}", true)]
    [InlineData(@"\sum\nolimits_{n}^{k}", false)]
    [InlineData(@"\int_{n}^{k}", false)]
    [InlineData(@"\int\limits_{n}^{k}", true)]
    [InlineData(@"\overbrace{x}_{n}^{k}", true)]
    [InlineData(@"\textstyle \overbrace{x}_{n}^{k}", true)]
    [InlineData("x_{n}^{k}", false)]
    public void Scripts_GoAboveAndBelowASumInADisplay(string tex, bool areLimits)
    {
        var formula = new Formula(tex);

        var (below, above) = (formula.Glyph('n'), formula.Glyph('k'));
        var nucleus = formula.Marks.Where(mark => mark != below && mark != above)
            .Select(mark => mark.Edges()).ToArray();
        Assert.Equal(areLimits, below.Edges().Top < nucleus.Min(edges => edges.Bottom));
        Assert.Equal(areLimits, above.Edges().Bottom > nucleus.Max(edges => edges.Top));
    }

    [Fact]
    public void Accent_IsOverTheMiddleOfASlantedLetter()
    {
        var formula = new Formula(@"\hat{d}");

        // the font says that the middle of a d, for an accent, is right of the middle of its 0.520 em
        var hat = formula.Glyph('\u0302').Edges();
        Assert.True((hat.Left + hat.Right) / 2 > 0.520 / 2 + 0.05);
        Assert.True(hat.Bottom > formula.Glyph('d').Edges().Top - 0.05);
    }

    [Theory]
    [InlineData(@"\left( x \right)", 1)]
    [InlineData(@"\left( \frac{a}{b} \right)", 1)]
    [InlineData(@"\begin{pmatrix} 1 \\ 2 \\ 3 \\ 4 \\ 5 \end{pmatrix}", 3)] // more than the tallest glyph
    public void Brackets_AreNearlyAsTallAsWhatIsInThem(string tex, int leastPieces)
    {
        var formula = new Formula(tex);

        var left = formula.Marks.Where(mark => mark.Character?.Value == '(').Select(mark => mark.Edges()).ToArray();
        Assert.True(left.Length >= leastPieces);

        // the middle is on the axis, and they are at most 5 points shorter in all
        var (bottom, top) = (left.Min(edges => edges.Bottom), left.Max(edges => edges.Top));
        Assert.Equal(AxisHeight, (bottom + top) / 2, 2);
        Assert.True(top - bottom >= formula.Height + formula.Depth - 0.51);
    }

    [Fact]
    public void Brackets_WhenPutTogether_HaveNoGapsBetweenThePieces()
    {
        for (var rows = 4; rows < 30; rows++)
        {
            var column = string.Join(@" \\ ", Enumerable.Repeat("1", rows));
            foreach (var kind in new[] { "pmatrix", "bmatrix", "Bmatrix", "vmatrix" })
            {
                var marks = new Formula($@"\begin{{{kind}}} {column} \end{{{kind}}}").Marks;
                var pieces = marks.Where(mark => mark.X == 0).Select(mark => mark.Edges())
                    .OrderBy(edges => edges.Bottom).ToArray();

                Assert.True(pieces.Length >= 3 || rows == 4);
                Assert.All(pieces.Zip(pieces.Skip(1)), pair => Assert.True(pair.First.Top > pair.Second.Bottom));
            }
        }
    }

    [Fact]
    public void Table_HasItsMiddleOnTheAxisAndItsRowsALineApart()
    {
        var formula = new Formula(@"\begin{matrix} a & b \\ c & d \end{matrix}");

        // a strut of 8.4 points above each baseline and 3.6 below, so 24 points in all
        AssertNear([AxisHeight + 1.2, 1.2 - AxisHeight], [formula.Height, formula.Depth]);
        Assert.Equal(1.2, formula.Glyph('a').Y - formula.Glyph('c').Y, 12);
        Assert.Equal(formula.Glyph('a').Y, formula.Glyph('b').Y, 12);
    }

    [Fact]
    public void Aligned_HasEqualSignsBelowEachOther()
    {
        var formula = new Formula(@"\begin{aligned} a + b &= 1 \\ -c &= 2 \end{aligned}");

        var signs = formula.Marks.Where(mark => mark.Character?.Value == '=').ToArray();
        Assert.Equal(signs[0].X, signs[1].X, 12);
        Assert.Equal(1.5, signs[0].Y - signs[1].Y, 12);

        // a sign at the start of a cell stays one
        Assert.Equal(0.778, formula.Glyph('c').X - formula.Glyph('\u2212').X, 9);
    }

    [Fact]
    public void Array_HasALineBetweenTheColumnsThatAskForIt()
    {
        var formula = new Formula(@"\left[\begin{array}{cc|c} 1 & 0 & 3 \\ 0 & 1 & 4 \end{array}\right]");

        var line = formula.Bar().Edges();
        var zeros = formula.Marks.Where(mark => mark.Character?.Value == '0');
        Assert.True(line.Left > zeros.Max(mark => mark.Edges().Right));
        Assert.True(line.Right < formula.Glyph('3').Edges().Left);
        Assert.Equal(2.4, line.Top - line.Bottom, 12);
    }

    [Fact]
    public void Boxed_HasAFrameAroundAllOfIt()
    {
        var formula = new Formula(@"\boxed{x}");

        var bars = formula.Marks.Where(mark => mark.Character is null).Select(mark => mark.Edges()).ToArray();
        Assert.Equal(4, bars.Length);
        AssertNear(
            [0, -formula.Depth, formula.Width, formula.Height],
            [
                bars.Min(bar => bar.Left), bars.Min(bar => bar.Bottom),
                bars.Max(bar => bar.Right), bars.Max(bar => bar.Top),
            ]);
    }

    [Fact]
    public void Phantom_TakesTheRoomOfWhatItHides()
    {
        var formula = new Formula(@"\phantom{\frac{a}{b}}");
        var shown = new Formula(@"\frac{a}{b}");

        Assert.Empty(formula.Marks);
        AssertNear([shown.Width, shown.Height, shown.Depth], [formula.Width, formula.Height, formula.Depth]);
    }

    private static void AssertNear(IEnumerable<double> expected, IEnumerable<double> actual)
    {
        // only rounding, as both add up the same whole numbers of units
        Assert.Equal(expected.Select(value => Math.Round(value, 9)), actual.Select(value => Math.Round(value, 9)));
    }
}

namespace Covary.Typesetting.Tests;

public class FormulaTests
{
    [Fact]
    public void Marks_WhenFraction_AreTwoLettersAndABar()
    {
        var formula = new Formula(@"\frac{a}{b}");

        // 1.2 points on both sides of the bar, which is as wide as the wider letter: a has 0.529 em, and b 0.443 em
        // with its slant
        var bar = formula.Bar().Edges();
        Assert.Equal(0.12, bar.Left, 12);
        Assert.Equal(0.12 + 0.529, bar.Right, 12);
        Assert.Equal(0.12 + 0.529 + 0.12, formula.Width, 12);

        // b goes in the middle
        Assert.Equal(0.12, formula.Glyph('a').X, 12);
        Assert.Equal(0.12 + (0.529 - 0.443) / 2, formula.Glyph('b').X, 12);
    }

    [Fact]
    public void Marks_WhenInAScript_AreTheSameCharacterWithAnotherOutline()
    {
        var formula = new Formula("x^x");

        Assert.Equal(formula.Marks[0].Character, formula.Marks[1].Character);
        Assert.NotEqual(formula.Marks[0].Outline, formula.Marks[1].Outline);
        Assert.Equal([1, 0.7], formula.Marks.Select(mark => mark.Size));
    }

    [Fact]
    public void Marks_KnowTheTexThatTheyAreFrom()
    {
        var formula = new Formula(@"1 + \sqrt{ab}");

        string TexOf(Mark mark) => formula.Tex[mark.Start..mark.End];
        Assert.Equal(["1", "+", @"\sqrt{ab}", @"\sqrt{ab}", "a", "b"], formula.Marks.Select(TexOf));
    }

    [Fact]
    public void Outline_WhenLetterHasAHole_HasTwoClosedLines()
    {
        var o = new Formula("o").Marks.Single();

        Assert.Equal(2, o.Outline.Count);
        foreach (var line in o.Outline)
        {
            // each piece begins where the one before ended, and the first where the last did
            for (var i = 0; i < line.Count; i++) Assert.Equal(line[i].To, line[(i + 1) % line.Count].From);
        }
    }

    [Fact]
    public void Terms_AreThePartsOfTheOutermostRow()
    {
        var formula = new Formula(@"x^2 + 16x = \frac{a}{b} \quad");

        Assert.Equal(["x^2", "+", "16", "x", "=", @"\frac{a}{b}"], formula.Terms.Select(term => term.Tex));
        Assert.Equal(["x2", "+", "16", "x", "=", "|ab"], formula.Terms.Select(term => Sorted(term.Marks)));

        // the bar of a fraction can come before or after its parts
        static string Sorted(IReadOnlyList<Mark> marks) =>
            marks.OrderBy(mark => mark.Character is not null).ThenBy(mark => mark.Start).Text();
    }

    [Theory]
    [InlineData("x^2 + 6x + 9", "x^2", "x2")]
    [InlineData("x^2 + 6x + 9", "6x", "6x")]
    [InlineData("x^2 + 6x + 9", "6x+9", "6x+9")] // spaces make no difference
    [InlineData("x^{2} + 1", "x^2", "x2")] // and neither do braces around one thing
    [InlineData("{x}^2 + 1", "x^2", "x2")]
    [InlineData(@"\frac{b^2 - 4ac}{2a}", "b^2 - 4ac", "b2\u22124ac")] // inside a fraction
    [InlineData(@"\sqrt[3]{x + 1}", "3", "3")]
    [InlineData(@"e^{-x^2}", "x^2", "x2")] // a script of a script
    [InlineData(@"\left( a + b \right)^2", "a + b", "a+b")]
    [InlineData(@"\begin{pmatrix} a & b \\ c & d \end{pmatrix}", "c", "c")]
    [InlineData(@"\text{if $x > 0$}", "x > 0", "x>0")]
    [InlineData(@"a \leq b", @"a \le b", "a\u2264b")] // two names of one sign
    [InlineData(@"\sin x + 1", @"\sin x", "sinx")]
    [InlineData(@"a + \dots + b", @"\dots", "\u22ef")] // raised, although alone they are not
    [InlineData(@"2 \mathbf{x}", @"\mathbf{x}", "x")]
    public void Find_WhenItIsThere_GivesWhatIsDrawnForIt(string tex, string part, string drawn)
    {
        var found = Assert.Single(new Formula(tex).Find(part));

        Assert.Equal(drawn, found.Marks.Text());
    }

    [Theory]
    [InlineData("16", "6")] // a digit of a longer number
    [InlineData("16^2", "6")]
    [InlineData("3.14", "14")]
    [InlineData("x + .5", "5")]
    [InlineData("a + b^2", "a + b")] // the b is only a part of b^2
    [InlineData("x_1^2", "x^2")]
    [InlineData(@"\sin x", "s")]
    [InlineData("x", "y")]
    [InlineData(@"\mathbf{x}", "x")] // another character
    public void Find_WhenItIsNotAWholePart_FindsNothing(string tex, string part) =>
        Assert.Empty(new Formula(tex).Find(part));

    [Fact]
    public void Find_WhenThereAreSeveral_GivesThemInTheOrderOfTheTex()
    {
        var found = new Formula(@"x^2 + 6x + 9 = 7 + 9 + \frac{9}{x}").Find("9");

        Assert.Equal([11, 19, 29], found.Select(part => part.Start));
        Assert.Equal([12, 20, 30], found.Select(part => part.End));
    }

    [Fact]
    public void Find_GivesTheMarksOfTheFormulaItself()
    {
        var formula = new Formula("a + b");

        Assert.Same(formula.Marks[2], formula.Find("b").Single().Marks.Single());
    }

    [Fact]
    public void IsWrittenLike_WhenInAnotherFormula_ComparesHowTheyAreWritten()
    {
        // which terms stay in one step of completing the square
        var before = new Formula("x^2 + 6x = 7");
        var after = new Formula("x^{2} + 6x + 9 = 16");

        var kept = before.Terms.Where(term => after.Terms.Any(term.IsWrittenLike));

        Assert.Equal(["x^2", "+", "6", "x", "="], kept.Select(term => term.Tex));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("{}")]
    public void Marks_WhenThereIsNothingToDraw_AreEmpty(string tex)
    {
        var formula = new Formula(tex);

        Assert.Empty(formula.Marks);
        Assert.Equal([0, 0, 0], [formula.Width, formula.Height, formula.Depth]);
    }

    [Fact]
    public void Find_WhenThereIsNothingToLookFor_Throws()
    {
        var error = Assert.Throws<ArgumentException>(() => new Formula("x").Find(@"\,"));

        Assert.Contains("nothing to look for", error.Message);
    }

    [Fact]
    public void Find_WhenThePartIsNoFormula_Throws() =>
        Assert.Throws<FormatException>(() => new Formula(@"\frac{a}{b}").Find(@"\frac{a}"));

    [Fact]
    public void Members_WhenGivenNull_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new Formula(null!));
        Assert.Throws<ArgumentNullException>(() => new Formula("x").Find(null!));
        Assert.Throws<ArgumentNullException>(() => new Formula("x").Terms[0].IsWrittenLike(null!));
    }
}

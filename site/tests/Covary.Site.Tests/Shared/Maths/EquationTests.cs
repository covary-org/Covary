using System.Text.RegularExpressions;
using Covary.Site.Shared.Maths;

namespace Covary.Site.Tests.Shared.Maths;

public class EquationTests
{
    [Fact]
    public void Build_WhenAnEquationIsInALine_WritesItInsideTheParagraph()
    {
        var page = TestSite.BuildLesson("# Coin flips\n\nThe mean is $np$.");

        Assert.Contains("<p>The mean is<span><span><math", page);
        Assert.Contains("<mrow><mi>n</mi><mi>p</mi></mrow>", page);
        Assert.DoesNotContain("display=\"block\"", page);
        Assert.DoesNotContain("$", page);
        Assert.Single(Regex.Matches(page, "<script")); // the one of the search
    }

    [Theory]
    [InlineData("$$\nx^2\n$$")]
    [InlineData("$$x^2$$")]
    public void Build_WhenAnEquationIsOnItsOwn_WritesItAsABlock(string equation)
    {
        var page = TestSite.BuildLesson($"# Coin flips\n\n{equation}");

        Assert.Contains("display=\"block\"", page);
        Assert.Contains("<msup><mi>x</mi><mn>2</mn></msup>", page);
    }

    [Theory]
    [InlineData(@"\vw\T \vx", @"\mathbf{w}^\top \mathbf{x}")]
    [InlineData(@"\vmu", @"\boldsymbol{\mu}")]
    [InlineData(@"\dd{y}{x}", @"\frac{d\,y}{d\,x}")]
    public void Write_WhenAnEquationUsesAShortName_DrawsWhatItStandsFor(string shorter, string longer)
    {
        // the annotation is the TeX as it was typed, and the only part that may differ
        static string Draw(string tex) =>
            Regex.Replace(new EquationWriter().Write(tex, onItsOwn: false), "<annotation.*?</annotation>", "");

        Assert.Equal(Draw(longer), Draw(shorter));
    }

    [Fact]
    public void Write_ForEveryShortName_CanDrawIt()
    {
        var writer = new EquationWriter();

        Assert.All(EquationWriter.Macros.Keys, name => writer.Write($"x {name}{{a}}{{b}}", onItsOwn: false));
    }

    [Theory]
    [InlineData(@"\def\vx{x}")]
    [InlineData(@"\newcommand{\vx}{\mathbf{x}")]
    public void ReadMacros_WhenALineIsSomethingElse_Throws(string line) =>
        Assert.Throws<FormatException>(() => EquationWriter.ReadMacros([line]));

    [Theory]
    [InlineData("$x^2\\T$", "Double superscript")]
    [InlineData("$\\pdd{f}{x^2}$", "Double superscript")]
    [InlineData("$2^\\Var$", "Got function '\\operatorname")]
    [InlineData("$$\na\nb\nc^2\\T\n$$", "Double superscript")]
    public void Build_WhenTheMistakeIsInsideAShortName_NamesTheEquation(string equation, string message)
    {
        var line = equation.StartsWith("$$") ? 4 : 3;

        Assert.StartsWith(
            $"content/Learn/Probability/CoinFlips.md({line}): {message}",
            Assert.Single(TestSite.FindMistakes($"# Coin flips\n\n{equation}")));
    }

    [Fact]
    public void Build_WhenAnEquationWithAShortNameHasAMistakeOfItsOwn_NamesItsLine() => Assert.Equal(
        "content/Learn/Probability/CoinFlips.md(6): Undefined control sequence: \\heads",
        Assert.Single(TestSite.FindMistakes("# Coin flips\n\n$$\n\\vx\\T \\vw\n+ b\n+ \\heads\n$$")));

    [Fact]
    public void Build_WhenAnEquationHasTwoLines_KeepsTheLineBreak()
    {
        var page = TestSite.BuildLesson("# Coin flips\n\n$$\na = b \\\\\nc = d\n$$");

        Assert.Contains("<mspace linebreak=\"newline\">", page);
    }

    [Fact]
    public void Build_WhenAnEquationHasAName_LetsALinkPointToIt()
    {
        var page = TestSite.BuildLesson("# Coin flips\n\n$$ {#square}\nx^2\n$$\n\nLook at [it](#square).");

        Assert.Contains("<span id=\"square\"><span><span><math", page);
        Assert.Contains("href=\"/probability/coin-flips/#square\"", page);
    }

    [Theory]
    [InlineData("Heads and\ntails with $\\heads$", 4, "Undefined control sequence: \\heads")]
    [InlineData("$$\nx = 1 \\\\\ny = \\heads\n$$", 5, "Undefined control sequence: \\heads")]
    [InlineData("$$\n\\sqrt{x\n$$", 4, "Expected '}', got 'EOF'")]
    [InlineData("Heads in $50%$", 3, "% comment has no terminating newline")]
    [InlineData("$\\href{https://example.com}{x}$", 3, "\\href does not work here")]
    public void Build_WhenAnEquationHasAMistake_NamesItsLine(string markdown, int line, string message)
    {
        var mistakes = TestSite.FindMistakes($"# Coin flips\n\n{markdown}");

        Assert.StartsWith($"content/Learn/Probability/CoinFlips.md({line}): {message}", Assert.Single(mistakes));
    }

    [Theory]
    [InlineData("It costs $5 or $10.", "It costs $5 or $10.")]
    [InlineData("It costs $5-$10.", "It costs $5-$10.")]
    [InlineData(@"It costs \$5, or 6 US\$.", "It costs $5, or 6 US$.")]
    public void Build_WhenADollarIsAPrice_KeepsIt(string markdown, string words)
    {
        var page = TestSite.BuildLesson($"# Coin flips\n\n{markdown}");

        Assert.Contains($"<p>{words}</p>", page);
        Assert.DoesNotContain("<math", page);
    }

    [Fact]
    public void Build_WhenOnlyOnePageHasAnEquation_LoadsTheStyleOfEquationsThere()
    {
        var site = TestSite.Build(
            [("Index.md", "# Learn maths"), ("Dice.md", "# Dice\n\n$x$"), ("Coins.md", "# Coins")],
            withDrafts: true);

        Assert.Contains("/katex/", site.Pages["/dice/"]);
        Assert.DoesNotContain("katex", site.Pages["/coins/"]);
        Assert.DoesNotContain("<math", site.Pages["/coins/"]);
    }
}

using System.Diagnostics;
using Covary.Typesetting.Reading;

namespace Covary.Typesetting.Tests;

/// <summary>Whatever the string, there is a formula or a FormatException, soon and without filling the stack.</summary>
public class HostileTexTests
{
    private static readonly string[] Pieces =
    [
        "{", "}", "{", "}", "^", "_", "'", "&", @"\\", "$", "%", "#", "~", " ", "[", "]", "(", ")", "|", ".", ",", "\\",
        "a", "f", "x", "1", "2.5", "+", "-", "=", "\u03b1", "\u00e9", "\u65e5", "\ud835", "\udc65", "\0", "--", "`",
        @"\frac", @"\dfrac", @"\cfrac", @"\binom", @"\sqrt", @"\sqrt[3]", @"\left(", @"\left.", @"\right)", @"\right.",
        @"\middle|", @"\big(", @"\Bigg|", @"\sum", @"\int", @"\lim", @"\limits", @"\nolimits", @"\hat", @"\widehat",
        @"\overline", @"\overrightarrow", @"\underbrace", @"\overset", @"\underset", @"\boxed", @"\phantom", @"\text",
        @"\textbf", @"\operatorname", @"\mathbf", @"\mathcal", @"\boldsymbol", @"\not", @"\dots", @"\pmod", @"\quad",
        @"\!", @"\hspace{-3em}", @"\displaystyle", @"\scriptscriptstyle", @"\substack", @"\hline", @"\le", @"\Gamma",
        @"\begin{matrix}", @"\end{matrix}", @"\begin{pmatrix}", @"\end{pmatrix}", @"\begin{cases}", @"\end{cases}",
        @"\begin{aligned}", @"\end{aligned}", @"\begin{array}{c|c}", @"\end{array}", @"\\[1em]", @"\\[-9em]",
        "{}", "{x}",
    ];

    [Fact]
    public void Formula_WhenGivenRandomPieces_IsLaidOutOrRefused()
    {
        var random = new Random(20261229);
        var drawn = 0;
        for (var i = 0; i < 20_000; i++)
        {
            var tex = string.Concat(random.GetItems(Pieces, random.Next(1, 12)));
            try
            {
                var formula = new Formula(tex);
                drawn++;

                // whatever is drawn has a place, and is from somewhere in the string
                Assert.True(double.IsFinite(formula.Width + formula.Height + formula.Depth));
                Assert.All(formula.Marks, mark => Assert.True(double.IsFinite(mark.X + mark.Y)));
                Assert.All(formula.Marks, mark => Assert.InRange(mark.Start, 0, mark.End - 1));
                Assert.All(formula.Marks, mark => Assert.InRange(mark.End, 1, tex.Length));
                AssertInside(TexReader.Read(tex), 0, tex.Length);
                foreach (var term in formula.Terms.Where(term => term.Marks.Count > 0))
                    Assert.True(formula.Find(term.Tex).Any(part => part.Start == term.Start), $"{term.Tex} in {tex}");
            }
            catch (FormatException error)
            {
                Assert.Contains("at index", error.Message);
            }
        }

        // both must come up often, or this tests little
        Assert.InRange(drawn, 1000, 19_000);
    }

    // only the empty nucleus of ^2 is from no characters at all
    private static void AssertInside(IReadOnlyList<Node> row, int start, int end)
    {
        foreach (var node in row.Where(node => node.IsDrawn))
        {
            Assert.InRange(node.Start, start, node.End);
            Assert.InRange(node.End, node.Start, end);
            Assert.True(node.Start < node.End || node is Group { Items: [] });
            foreach (var inner in node.Rows) AssertInside(inner, node.Start, node.End);
        }
    }

    [Theory]
    [InlineData(@"\sqrt{", "}")]
    [InlineData(@"\frac{1}{", "}")]
    [InlineData(@"\left( ", @" \right)")]
    [InlineData(@"\begin{pmatrix} ", @" \end{pmatrix}")]
    [InlineData(@"\hat{", "}^2")]
    public void Formula_WhenNestedAsDeepAsAllowed_NeedsLittleOfTheStack(string open, string close)
    {
        var tex = string.Concat(Enumerable.Repeat(open, 30)) + "x" + string.Concat(Enumerable.Repeat(close, 30));

        // a thread has 1 MB or more, and one of a program on a phone 512 KB. Matrices need the most, about
        // 140 KB on Arm and more on x64. A full stack would end the test run
        var marks = 0;
        var thread = new Thread(() => marks = new Formula(tex).Marks.Count, maxStackSize: 256 * 1024);
        thread.Start();
        thread.Join();

        Assert.True(marks >= 30);
    }

    [Theory]
    [InlineData(@"\left( \frac{1}{", @"} \right)", 15)] // the bracket has as much room above the axis as below it
    [InlineData(@"\overrightarrow{\hspace{99em}", "}", 11)]
    public void Formula_WhenABracketOrAnArrowWouldBeHuge_IsRefused(string open, string close, int depth)
    {
        string Nest(int levels) => string.Concat(Enumerable.Repeat(open, levels)) + "x"
            + string.Concat(Enumerable.Repeat(close, levels));

        Assert.NotEmpty(new Formula(Nest(5)).Marks);

        // each level takes a bracket about twice as long, and that would soon be put together from millions of pieces
        var error = Assert.Throws<FormatException>(() => new Formula(Nest(depth)));
        Assert.Contains("longer than 1000 em, at index", error.Message);
    }

    [Theory]
    [InlineData("x+", 20_000)]
    [InlineData("x_1^2", 10_000)]
    [InlineData("&", 5_000, @"\begin{matrix}", @"\end{matrix}")]
    [InlineData(@"\\", 5_000, @"\begin{matrix}", @"\end{matrix}")]
    [InlineData(@"\\[99em]", 9, @"\begin{pmatrix}", @"\end{pmatrix}")]
    [InlineData("a", 1_800, @"\overrightarrow{", "}")]
    [InlineData("a", 20_000, @"\text{", "}")]
    public void Formula_WhenLong_TakesTimeInStepWithItsLength(
        string piece, int times, string start = "", string end = "")
    {
        _ = new Formula("x"); // reads the font

        var watch = Stopwatch.StartNew();
        _ = new Formula(start + string.Concat(Enumerable.Repeat(piece, times)) + "1" + end);

        // about 20 ms each. Work that grew with the square of the length would take minutes
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"It took {watch.Elapsed}");
    }
}

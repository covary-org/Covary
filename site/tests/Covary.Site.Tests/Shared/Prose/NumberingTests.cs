using System.Text.RegularExpressions;

namespace Covary.Site.Tests.Shared.Prose;

public class NumberingTests
{
    private const string Address = "/probability/coin-flips/";

    [Fact]
    public void Build_WhenEquationsHaveNames_NumbersThemInOrder()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            From @eq-second, and then @eq-first.

            $$ {#eq-first}
            a = 1
            $$

            $$
            b = 2
            $$

            $$ {#other}
            c = 3
            $$

            $$ {#eq-second}
            d = 4
            $$
            """);

        Assert.Contains($"""From<a href="{Address}#eq-second">Equation 2</a>, and then""", page);
        Assert.Contains($"""<a href="{Address}#eq-first">Equation 1</a>.""", page);
        Assert.Equal(["1", "2"], Regex.Matches(page, @"\\tag\{(\d)\}").Select(tag => tag.Groups[1].Value));
    }

    [Fact]
    public void Build_WhenFiguresHaveNames_NumbersThemApartFromTheEquations()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            $$ {#eq-first}
            a = 1
            $$

            ```csharp {#fig-heads}
            Show("heads");
            ```

            ```csharp hidden {#fig-tails caption="Tails & more, in words"}
            Show("tails");
            ```

            See @fig-heads and @fig-tails.
            """);

        Assert.Contains("<samp>heads</samp></pre></div><p>Figure 1</p>", page);
        Assert.Contains("<samp>tails</samp></pre></div><p>Figure 2: Tails &amp; more, in words</p>", page);
        Assert.Contains($"""<a href="{Address}#fig-heads">Figure 1</a>""", page);
        Assert.Contains($"""<a href="{Address}#fig-tails">Figure 2</a>""", page);
        Assert.Contains("""id="fig-tails">""", page);
    }

    [Theory]
    [InlineData("Write to me@eq-mean.com.", "Write to me@eq-mean.com.")]
    [InlineData(@"Write \@eq-mean.", "Write @eq-mean.")]
    [InlineData("Write `@eq-mean`.", "Write<code>@eq-mean</code>.")]
    [InlineData("*See @eq-mean*, (@eq-mean).", ">Equation 1</a></em>, (<a")]
    public void Build_WhenAnAtSignIsInTheText_OnlyChangesAReference(string text, string expected) =>
        Assert.Contains(expected, TestSite.BuildLesson($"# Coin flips\n\n{text}\n\n$$ {{#eq-mean}}\nx\n$$"));

    [Theory]
    [InlineData("Heads and\ntails in @eq-mean.", 4, "this page has no equation called #eq-mean")]
    [InlineData("See @fig-mean.", 3, "this page has no figure called #fig-mean")]
    [InlineData("$$ {#eq-mean}\n\\sqrt{x\n$$", 4, "Expected '}', got 'EOF'")]
    [InlineData("$$ {#eq-mean}\nx \\tag{3}\n$$", 4, "Multiple \\tag")]
    [InlineData("```csharp {#fig-mean}\nvar x = 1;\n```", 3, "this figure shows nothing")]
    public void Build_WhenANumberHasAMistake_NamesItsLine(string markdown, int line, string message) =>
        Assert.StartsWith(
            $"content/Learn/Probability/CoinFlips.md({line}): {message}",
            Assert.Single(TestSite.FindMistakes($"# Coin flips\n\n{markdown}")));
}

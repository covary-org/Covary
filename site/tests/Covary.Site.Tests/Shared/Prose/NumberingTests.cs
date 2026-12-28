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

        Assert.Contains("<samp>heads</samp></pre></div><figcaption>Figure 1</figcaption></figure>", page);
        Assert.Contains(
            "<samp>tails</samp></pre></div><figcaption>Figure 2: Tails &amp; more, in words</figcaption>",
            page);
        Assert.Contains($"""<a href="{Address}#fig-heads">Figure 1</a>""", page);
        Assert.Contains($"""<a href="{Address}#fig-tails">Figure 2</a>""", page);
        Assert.Contains("""id="fig-tails">""", page);
    }

    [Fact]
    public void Build_WhenNumbersAreInListsAndDetails_FollowsTheOrderOfThePage()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ## Fig-leaves

            - First $$a = 1$${#eq-list}

            <details>
            <summary>More</summary>

            $$ {#eq-details}
            \begin{aligned} b &= 2 \\ c &= 3 \end{aligned}
            $$

            </details>

            | One |
            |---|
            | @eq-details, @eq-list |
            """);

        Assert.Contains("#eq-details\">Equation 2</a>,<a", page);
        Assert.Contains("#eq-list\">Equation 1</a>", page);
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
    [InlineData("$$\nx \\tag{3}\n$$", 3, "the site writes the numbers")]
    [InlineData("$$\n\\begin{align}\nx\n\\end{align}\n$$", 3, "\\begin{align} numbers its own lines")]
    [InlineData("$$\nx\n$$\n\nSee @eq_mean.", 7, "this page has no equation called #eq_mean")]
    [InlineData("See @Eq-mean.", 3, "this page has no equation called #Eq-mean")]
    [InlineData("$$ {#eq-a_b}\nx\n$$", 3, "#eq-a_b gets no number")]
    [InlineData("$$ {#eq-bb}\nx\n$$\n\nSee @eq-bb_c.", 7, "this page has no equation called #eq-bb_c")]
    [InlineData("$$x$$ {#eq-mean}", 3, "#eq-mean is not on an equation")]
    [InlineData("$$ {#fig-mean}\nx\n$$", 3, "#fig-mean is not on a csharp block")]
    [InlineData("$$ {#eq-mean}\nx\n$$\n\n[See @eq-mean](https://covary.org)", 7, "@eq-mean becomes a link")]
    [InlineData("<details>\n<summary>See @eq-mean</summary>\n\nx\n\n</details>", 3, "a reference does not work")]
    [InlineData("```csharp {#fig-mean caption=Two words}\nShow(\"x\");\n```", 3, "words does nothing here")]
    [InlineData("```csharp {#fig-mean Caption=\"A\"}\nShow(\"x\");\n```", 3, "Caption does nothing here")]
    [InlineData("```csharp {#fig-mean caption=\"\"}\nShow(\"x\");\n```", 3, "this caption has no words")]
    [InlineData("```csharp {#fig-mean caption=\"$x$\"}\nShow(\"x\");\n```", 3, "a caption is plain words")]
    [InlineData("```csharp {#mean caption=\"A\"}\nShow(\"x\");\n```", 3, "a caption needs a name")]
    [InlineData("```csharp {#fig-mean}\nvar x = 1;\n```", 3, "this figure shows nothing")]
    public void Build_WhenANumberHasAMistake_NamesItsLine(string markdown, int line, string message) =>
        Assert.StartsWith(
            $"content/Learn/Probability/CoinFlips.md({line}): {message}",
            Assert.Single(TestSite.FindMistakes($"# Coin flips\n\n{markdown}")));
}

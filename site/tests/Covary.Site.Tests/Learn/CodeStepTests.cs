using System.Net;
using System.Text.RegularExpressions;

namespace Covary.Site.Tests.Learn;

public class CodeStepTests
{
    [Fact]
    public void Build_WhenTwoBlocksRun_SharesTheirVariables()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            using Covary.Numerics.Distributions;

            var flips = new Binomial(trials: 3, successProbability: 0.6);
            ```

            ```csharp {#two-heads}
            Show($"{flips.Probability(2):F3}");
            ```

            Look at [two heads](#two-heads).
            """);

        // 3 * 0.6^2 * 0.4 = 0.432
        Assert.Contains("<pre><samp>0.432</samp></pre>", page);
        Assert.Contains("""<div id="two-heads"><div>""", page);
        Assert.Contains("""<a href="/probability/coin-flips/#two-heads">two heads</a>""", page);
    }

    [Fact]
    public void Build_WhenABlockIsHidden_LeavesOutItsCodeAndStillRunsIt()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp hidden {#flips}
            var flips = Slider("Flips", from: 1, to: 5, step: 1, start: 3);
            Show($"{flips} flips");
            ```

            ```csharp
            Show($"{flips + 1} coins");
            ```

            Look at [the flips](#flips).
            """);

        Assert.DoesNotContain("from:", page);
        Assert.Contains("<input type=\"range\"", page);
        Assert.Contains("<pre><samp>3 flips</samp></pre>", page);
        Assert.Contains("<pre><samp>4 coins</samp></pre>", page);
        Assert.Contains("<div id=\"flips\"></div>", page);
    }

    [Fact]
    public void Build_WhenTheSameCodeInFSharpIsBelow_PutsBothInOneBox()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```fsharp hidden
            open Covary.Plots
            ```

            ```csharp
            var flips = 3;
            Show($"{flips} flips");
            ```

            ```fsharp
            let flips = 3
            Show $"{flips} flips"
            ```

            ```csharp
            Show("heads");
            ```
            """);

        // without it, the page would show both languages at once
        Assert.Contains("document.documentElement.dataset.code = ", page);
        Assert.DoesNotContain("Covary.Plots", page);
        Assert.Single(Regex.Matches(page, "data-language=\"fsharp\""));
        Assert.Equal(2, Regex.Count(page, "data-language=\"csharp\""));
        Assert.Matches("(?s)data-language=\"csharp\".*data-language=\"fsharp\".*<samp>3 flips.*<samp>heads", page);
    }

    [Theory]
    [InlineData("```fsharp\nlet x = 1\n```", 3, "put this right below the csharp block")]
    [InlineData("```csharp hidden\nvar x = 1;\n```\n\n```fsharp\nlet x = 1\n```", 7, "put this right below")]
    [InlineData("```csharp\nvar x = 1;\n```\n\nWords.\n\n```fsharp\nlet x = 1\n```", 9, "put this right below")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n```F#\nlet x = 1\n```", 7, "write fsharp instead of F#")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n```fsharp {#name}\nlet x = 1\n```", 7, "only hidden can follow fsharp")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n```fsharp {caption=\"A\"}\nlet x = 1\n```", 7, "only hidden can follow")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n ```fsharp\nlet x = 1\n```", 7, "start this with ```fsharp")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n``` fsharp\nlet x = 1\n```", 7, "start this with ```fsharp")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n~~~fsharp\nlet x = 1\n~~~", 7, "start this with ```fsharp")]
    [InlineData("```csharp\nvar x = 1;\n```\n\n````fsharp\nlet x = 1\n````", 7, "start this with ```fsharp")]
    [InlineData("```csharp\nvar x = 1;\n````\n\n```fsharp\nlet x = 1\n```", 3, "start this with ```csharp")]
    [InlineData("````csharp\nvar x = 1;\n````\n\n```fsharp\nlet x = 1\n```", 3, "start this with ```csharp")]
    public void Build_WhenFSharpIsInTheWrongPlace_NamesItsLine(string markdown, int line, string message) =>
        Assert.StartsWith(
            $"content/Learn/Probability/CoinFlips.md({line}): {message}",
            Assert.Single(TestSite.FindMistakes($"# Coin flips\n\n{markdown}")));

    [Fact]
    public void Build_WhenABlockShowsText_PutsItInTheBoxAndAPictureBelow()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            Show("heads");
            ```

            ```csharp
            var plot = new Covary.Plots.Plot { Title = "Flips" };
            plot.Line([0, 1], [0, 1]);
            Show(plot);
            ```
            """);

        Assert.Contains("</code></pre><div data-result><pre><samp>heads</samp></pre></div></div>", page);
        Assert.Matches("</pre></div>(<script[^>]*></script>)?</div><div data-result><div [^>]*role=\"img\"", page);
    }

    [Fact]
    public void Build_WhenASliderIsAbove_PutsTheResultBelowTheBox()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            var flips = Slider("Flips", from: 1, to: 5, step: 1, start: 3);
            ```

            ```csharp
            Show($"{flips} flips");
            ```
            """);

        Assert.DoesNotContain("</code></pre><div data-result>", page);
        Assert.Contains("<div data-result><pre><samp>3 flips</samp></pre></div>", page);
    }

    [Fact]
    public void Build_WhenABlockIsBeside_PutsTheWordsUpToTheNextBlockInAColumn()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp hidden beside {#flips}
            Show("heads");
            ```

            One.

            $$
            x = 1
            $$

            - Two

            ## Next

            Three.
            """);

        page = page.Replace("\n", "");
        Assert.Matches("<div><div><div id=\"flips\"></div>.*heads.*</div><div><p>One.</p>", page);
        Assert.Matches("<li>Two</li></ul></div></div><h2", page);
    }

    [Fact]
    public void Build_WhenTwoBlocksAreBesideInDetails_GivesEachItsOwnWords()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            <details>
            <summary>More</summary>

            ```csharp hidden beside {#fig-one caption="Heads"}
            Show("heads");
            ```

            ```fsharp hidden
            open System
            ```

            One.

            ```csharp hidden beside
            Show("tails");
            ```

            Two.

            </details>
            """).Replace("\n", "");

        Assert.Matches("Figure 1: Heads</figcaption></figure></div><div><p>One.</p></div></div><div><div>", page);
        Assert.Matches("tails.*</div><div><p>Two.</p></div></div></details>", page);
    }

    [Theory]
    [InlineData("```csharp hidden beside\nShow(\"heads\");\n```\n\n## Next", "there are no words to go beside this")]
    [InlineData("```csharp hidden beside\nShow(\"heads\");\n```\n\n[a]: https://covary.org", "there are no words")]
    [InlineData("```csharp hidden beside\nvar x = 1;\n```\n\nWords.", "this shows nothing, so no words can go")]
    [InlineData("```csharp beside\nShow(\"heads\");\n```\n\nWords.", "only hidden or hidden beside")]
    public void Build_WhenBesideHasAMistake_NamesItsLine(string markdown, string message) =>
        Assert.StartsWith(
            $"content/Learn/Probability/CoinFlips.md(3): {message}",
            Assert.Single(TestSite.FindMistakes($"# Coin flips\n\n{markdown}")));

    [Fact]
    public void Build_WhenABlockShowsTwoResults_PutsBothBelowIt()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            var flips = 3;
            ```

            ```csharp
            Show("heads");
            Show("tails");
            ```

            The end.
            """);

        Assert.Matches("<samp>heads</samp>.*<samp>tails</samp>.*The end.", page);
    }

    [Fact]
    public void Build_WhenCodeAndResultHoldHtml_EscapesThem()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            Show("<b>heads</b>");
            ```
            """);

        Assert.Contains("Show(<span>&quot;&lt;b&gt;heads&lt;/b&gt;&quot;</span>);</span></code>", page);
        Assert.Contains("<pre><samp>&lt;b&gt;heads&lt;/b&gt;</samp></pre>", page);
    }

    [Theory]
    [InlineData("var x = 1.5;", "keyword:var literal:1.5")]
    [InlineData("var x = Math.Sqrt(4); // two", "keyword:var type:Math literal:4 quiet:// two")]
    [InlineData("Lazy<double> x = new(() => 1);", "type:Lazy keyword:double keyword:new literal:1")]
    [InlineData("var x = $\"{Math.PI:F2}\";", "keyword:var literal:$\" type:Math literal:: literal:F2 literal:\"")]
    [InlineData("var x = $@\"a{1}\";", "keyword:var literal:$@\" literal:a literal:1 literal:\"")]
    [InlineData("var x = $\"\"\"a{1}\"\"\";", "keyword:var literal:$\"\"\" literal:a literal:1 literal:\"\"\"")]
    [InlineData("var x = \"a\"u8;", "keyword:var literal:\"a\"u8")]
    public void Build_WhenCodeIsShown_ColoursItsParts(string code, string colours)
    {
        var site = TestSite.Build(
            [("Index.md", "# Learn maths"), ("Dice.md", $"# Dice\n\n```csharp\n{code}\n```")],
            withDrafts: true);

        var parts = Regex.Matches(
            site.Pages["/dice/"],
            "<span class=\"text-(keyword|literal|type|quiet)\">(.*?)</span>");
        Assert.Equal(
            colours,
            string.Join(" ", parts.Select(part => $"{part.Groups[1]}:{WebUtility.HtmlDecode(part.Groups[2].Value)}")));
    }

    [Fact]
    public void Build_WhenCodeIsShown_KeepsEveryCharacter()
    {
        const string code =
            "var x = 1;  \n\n\tvar y = \"\"\"\n    a < b\n      c\n    \"\"\";\n" +
            "var isLess = 0<x;\n#if DEBUG\nx = 2;\n#endif\n// the last line";

        var site = TestSite.Build(
            [("Index.md", "# Learn maths"), ("Dice.md", $"# Dice\n\n```csharp\n{code}\n```")],
            withDrafts: true);

        var html = Regex.Match(site.Pages["/dice/"], "(?s)<pre [^>]*><code>.*?</code></pre>").Value;
        Assert.Equal(code, WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", "")));
    }

    [Fact]
    public void Build_WhenAPlotIsShown_DrawsItWithItsTitleForAScreenReader()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            var plot = new Covary.Plots.Plot { Title = "Heads & tails" };
            plot.Bars([0, 1], [0.4, 0.6]);
            Show(plot);
            ```
            """);

        Assert.Contains("""<div role="img" aria-label="Heads &amp; tails"><svg""", page);
    }

    [Theory]
    [InlineData("", "aria-label=\"Two bars\"")]
    [InlineData("Title = \"Heads\"", "aria-label=\"Heads. Two bars\"")]
    public void Build_WhenAPlotHasADescription_KeepsItForAScreenReader(string title, string label)
    {
        var page = TestSite.BuildLesson($$"""
            # Coin flips

            ```csharp hidden
            var plot = new Covary.Plots.Plot { {{title}} };
            plot.Bars([0, 1], [0.4, 0.6]);
            Show(plot, "Two bars");
            ```
            """);

        Assert.Contains(label, page);
        Assert.Single(Regex.Matches(page, "Two bars")); // it is not drawn as well
    }

    [Fact]
    public void Build_WhenAFigureIsShown_DrawsItWithEveryTitleForAScreenReader()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            var fair = new Covary.Plots.Plot { Title = "Fair" };
            fair.Bars([0, 1], [0.5, 0.5]);
            var bent = new Covary.Plots.Plot { Title = "Bent" };
            bent.Bars([0, 1], [0.4, 0.6]);
            Show(new Covary.Plots.Figure([fair, bent]) { Title = "Two coins" });
            ```
            """);

        Assert.Contains("""<div role="img" aria-label="Two coins. Fair. Bent">""", page);
        // the figure, and each plot with its frame inside it. The icon in the menu is hidden from a screen reader
        Assert.Equal(5, Regex.Count(page, "<svg(?! aria-hidden)"));
    }

    [Theory]
    [InlineData("new Covary.Plots.Plot()", "plot a Title or a description (Parameter 'plot')")]
    [InlineData("new Covary.Plots.Plot(), \" \"", "plot a Title or a description (Parameter 'plot')")]
    [InlineData("new Covary.Plots.Figure([new Covary.Plots.Plot()])", "figure a Title (Parameter 'figure')")]
    public void Build_WhenAPictureHasNoWords_NamesTheLine(string picture, string message)
    {
        var mistakes = TestSite.FindMistakes($"# Coin flips\n\n```csharp\nShow({picture});\n```");

        Assert.Equal(
            $"content/Learn/Probability/CoinFlips.md(4): Give the {message}",
            Assert.Single(mistakes));
    }

    [Fact]
    public void Build_WhenASliderStartsOnAStep_RunsWithItsStart()
    {
        // 1.2 is 12 steps of 0.1, although 1.2 / 0.1 is not exactly 12 as a double
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            Show($"{Slider("Length", from: 0, to: 4, step: 0.1, start: 1.2):F1}");
            ```
            """);

        Assert.Contains("<pre><samp>1.2</samp></pre>", page);
    }

    [Theory]
    [InlineData("from: 0, to: 4, step: 0.5, start: 1.2", "1.2 is not a whole number of steps of 0.5 from 0")]
    [InlineData("from: 0, to: 1, step: 0.1, start: 1.2", "start ('1.2') must be less than or equal to '1'")]
    [InlineData("from: 2, to: 4, step: 0.1, start: 1.2", "start ('1.2') must be greater than or equal to '2'")]
    [InlineData("from: 4, to: 0, step: 0.1, start: 1.2", "from ('4') must be less than or equal to '0'")]
    [InlineData("from: 0, to: 4, step: 0, start: 1.2", "step ('0') must be a non-negative and non-zero value")]
    public void Build_WhenASliderCannotShowItsStart_NamesTheLine(string range, string message)
    {
        var mistakes = TestSite.FindMistakes($$"""
            # Coin flips

            ```csharp
            Slider("Length", {{range}});
            ```
            """);

        Assert.StartsWith($"content/Learn/Probability/CoinFlips.md(4): {message}", Assert.Single(mistakes));
    }

    [Fact]
    public void Build_WhenABlockHasSliders_PutsThemBelowItsResult()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ```csharp
            var length = Slider("Length <cm>", from: 0, to: 4, step: 0.1, start: 1.2);
            Show($"{length * Slider("Width", from: 1, to: 2, step: 0.5, start: 2):F1}");
            ```
            """);

        Assert.Matches("</code></pre>.*<samp>2.4</samp>.*Length &lt;cm&gt;.*Width", page);
        Assert.Contains("""type="range" autocomplete="off" min="0" max="4" step="0.1" value="1.2">""", page);
        Assert.Contains("""type="range" autocomplete="off" min="1" max="2" step="0.5" value="2">""", page);
        Assert.Contains("data-lesson=\"Learn/Probability/CoinFlips.md\"", page);

        // 1.2 has three characters, and so has the longest value on the way from 0 to 4
        Assert.Contains("style=\"min-width: 3ch\"", page);
    }

    [Fact]
    public void Build_WhenALessonHasNoSlider_LoadsNoCode()
    {
        var page = TestSite.BuildLesson("# Coin flips\n\n```csharp\nShow(\"heads\");\n```\n");

        Assert.DoesNotContain("sliders.js", page);
        Assert.DoesNotContain("_framework", page);
    }

    [Fact]
    public void Run_WhenAReaderMovesTheSliders_GivesEachItsValue()
    {
        const string text = """
            # Coin flips

            ```csharp
            var length = Slider("Length", from: 0, to: 4, step: 0.1, start: 1.2);
            ```

            ```csharp
            var width = Slider("Width", from: 1, to: 2, step: 0.5, start: 2);
            Show($"{length:F1} by {width:F1}");
            ```
            """;
        var lesson = TestSite.Compile([("Flips.md", text)])("Flips.md");

        lesson.Run([3.5, 1.5]);

        Assert.Equal("<pre><samp>3.5 by 1.5</samp></pre>", lesson.Steps[1].Html);
        Assert.Equal(1.2, Assert.Single(lesson.Steps[0].Sliders).Start);
    }

    [Fact]
    public void Build_WhenTheCodeFailsAtTheEndOfASlider_NamesTheSliderAndTheLine()
    {
        var mistakes = TestSite.FindMistakes("""
            # Coin flips

            ```csharp
            var weight = Slider("Weight", from: 0, to: 1, step: 0.5, start: 0.5);
            var bias = Slider("Bias", from: 0, to: 2, step: 0.5, start: 0.5);
            if (bias > 1) throw new InvalidOperationException("the coin is lost");
            ```
            """);

        Assert.Equal(
            "content/Learn/Probability/CoinFlips.md(6): with Bias at 2, the coin is lost",
            Assert.Single(mistakes));
    }

    [Theory]
    [InlineData("if (trials > 5) Slider(\"More\", from: 0, to: 1, step: 1, start: 0);", 9)]
    [InlineData("Slider(\"Heads\", from: 0, to: trials, step: 1, start: 0);", 0)]
    public void Build_WhenASliderChangesTheOthers_NamesItAndTheBlock(string code, int end)
    {
        var mistakes = TestSite.FindMistakes($"""
            # Coin flips

            ```csharp
            var trials = Slider("Trials", from: 0, to: 9, step: 1, start: 3);
            ```

            ```csharp
            {code}
            ```
            """);

        Assert.Contains(
            $"content/Learn/Probability/CoinFlips.md(8): with Trials at {end}, this block has other sliders", mistakes);
    }

    [Fact]
    public void Build_WhenCodeThrows_NamesTheLineThatThrew()
    {
        var mistakes = TestSite.FindMistakes("""
            # Coin flips

            ```csharp
            Show("heads");
            Show("tails");
            throw new InvalidOperationException("the coin is lost");
            ```
            """);

        Assert.Equal("content/Learn/Probability/CoinFlips.md(6): the coin is lost", Assert.Single(mistakes));
    }

    [Fact]
    public void Build_WhenLinesEndTheWindowsWay_RunsTheCode()
    {
        var page = TestSite.BuildLesson("# Coin flips\r\n\r\n```csharp\r\nShow(\"heads\");\r\n```\r\n");

        Assert.Contains("<pre><samp>heads</samp></pre>", page);
    }

    [Fact]
    public void Build_WhenABlockIsIndented_SaysThatItDidNotRun()
    {
        var mistakes = TestSite.FindMistakes("""
            # Coin flips

            - A list

              ```csharp
              Show("heads");
              ```
            """);

        Assert.StartsWith("content/Learn/Probability/CoinFlips.md(5): this code did not run", Assert.Single(mistakes));
    }

    [Fact]
    public void Build_WhenABlockIsInsideALongerFence_ShowsItWithoutRunningIt()
    {
        var page = TestSite.BuildLesson("""
            # Coin flips

            ````markdown
            ```csharp
            this is not C#
            ```
            ````
            """);

        Assert.Contains("this is not C#", page);
        Assert.DoesNotContain("<samp>", page);
    }
}

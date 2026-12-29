using Covary.Plots;

namespace Covary.Animate.Tests;

public class SceneColorTests
{
    [Fact]
    public void In_WhenAColorIsNamedByItsJob_IsTheOneOfTheTheme()
    {
        (SceneColor Color, string Night, string Paper)[] rows =
        [
            (SceneColor.Background, "#141b30", "#fffcf6"),
            (SceneColor.Ink, "#e8e5dc", "#1b2140"),
            (SceneColor.Quiet, "#b7c0d5", "#565c78"),
            (SceneColor.Faint, "#3c4a68", "#dedbd3"),
            (SceneColor.Blue, "#a9caff", "#2f45b8"),
            (SceneColor.Apricot, "#ffce98", "#ffd0a0"),
            (SceneColor.Green, "#5fd3a8", "#128066"),
            (SceneColor.Rust, "#f08a5d", "#b04c06"),
            (SceneColor.Red, "#ff8088", "#b3261e"),
        ];

        Assert.All(rows, row =>
        {
            Assert.Equal((PlotColor.FromHex(row.Night), 1), row.Color.In(Theme.Night));
            Assert.Equal((PlotColor.FromHex(row.Paper), 1), row.Color.In(Theme.Paper));
        });
    }

    [Fact]
    public void In_WhenAColorIsExact_IsTheSameInEveryTheme()
    {
        SceneColor fromPlot = PlotColor.Blue;
        var fromHex = SceneColor.FromHex("#2f45b8");

        Assert.Equal((PlotColor.Blue, 1), fromPlot.In(Theme.Night));
        Assert.Equal((PlotColor.Blue, 1), fromPlot.In(Theme.Paper));
        Assert.Equal(fromPlot, fromHex);
    }

    [Fact]
    public void FromHex_WhenItIsNotAColor_ShowsWhatWasGiven()
    {
        Assert.Contains("'orange'", Assert.Throws<ArgumentException>(() => SceneColor.FromHex("orange")).Message);
    }

    [Fact]
    public void WithOpacity_WhenItHasOneAlready_TakesItsPlace()
    {
        var color = SceneColor.Ink.WithOpacity(0.5).WithOpacity(0.25);

        Assert.Equal((Theme.Night.Ink, 0.25), color.In(Theme.Night));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1e-6)]
    [InlineData(1)]
    public void WithOpacityAndMix_WhenFromZeroToOne_AreAllowed(double value)
    {
        Assert.Equal(value, SceneColor.Ink.WithOpacity(value).In(Theme.Night).Opacity);
        SceneColor.Ink.Mix(SceneColor.Blue, value);
    }

    [Theory]
    [InlineData(-1e-6)]
    [InlineData(1.000001)]
    [InlineData(1e6)]
    [InlineData(double.NaN)]
    public void WithOpacityAndMix_WhenOutsideZeroToOne_Throw(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>("opacity", () => SceneColor.Ink.WithOpacity(value));
        Assert.Throws<ArgumentOutOfRangeException>("t", () => SceneColor.Ink.Mix(SceneColor.Blue, value));
    }

    [Fact]
    public void WithOpacityAndMix_WhenOnlyRoundingIsOutsideZeroToOne_CountAsTheEnd()
    {
        // 1.0000000000000002 is what a cosine can give
        Assert.All([Math.BitIncrement(1), 1 + 9e-10], one =>
        {
            Assert.Equal(SceneColor.Red, SceneColor.Ink.Mix(SceneColor.Red, one));
            Assert.Equal(SceneColor.Ink, SceneColor.Ink.WithOpacity(one));
        });
        Assert.All([-double.Epsilon, -9e-10], zero =>
        {
            Assert.Equal(SceneColor.Ink, SceneColor.Ink.Mix(SceneColor.Red, zero));
            Assert.Equal(SceneColor.Ink.WithOpacity(0), SceneColor.Ink.WithOpacity(zero));
        });
        Assert.All([-2e-9, 1 + 2e-9], outside =>
        {
            Assert.Throws<ArgumentOutOfRangeException>("t", () => SceneColor.Ink.Mix(SceneColor.Red, outside));
            Assert.Throws<ArgumentOutOfRangeException>("opacity", () => SceneColor.Ink.WithOpacity(outside));
        });
    }

    [Fact]
    public void Mix_WhenPartOfTheWay_IsInBetweenInEveryAmount()
    {
        SceneColor from = new PlotColor(0, 100, 200);
        SceneColor to = new PlotColor(200, 100, 0);

        var quarter = from.Mix(to.WithOpacity(0), 0.25);

        Assert.Equal((new PlotColor(50, 100, 150), 0.75), quarter.In(Theme.Night));
    }

    [Fact]
    public void Mix_WhenAColorIsNamedByItsJob_StillFollowsTheTheme()
    {
        var dark = Theme.Night with { Ink = new PlotColor(100, 100, 100) };
        var light = Theme.Night with { Ink = new PlotColor(200, 200, 200) };
        var half = SceneColor.Ink.Mix(new PlotColor(0, 0, 0), 0.5);

        Assert.Equal(new PlotColor(50, 50, 50), half.In(dark).Color);
        Assert.Equal(new PlotColor(100, 100, 100), half.In(light).Color);
    }

    [Fact]
    public void Mix_WhenMixedAgain_RoundsOnlyOnce()
    {
        // 1, 0.75, 0.56 and 0.42, which is drawn as 0. Rounded at every step it would have stayed 1
        SceneColor black = new PlotColor(0, 0, 0);
        SceneColor color = new PlotColor(1, 1, 1);
        for (var i = 0; i < 3; i++) color = color.Mix(black, 0.25);

        Assert.Equal(new PlotColor(0, 0, 0), color.In(Theme.Night).Color);
    }

    [Fact]
    public void Mix_WhenAtEitherEnd_EqualsThatColor()
    {
        Assert.Equal(SceneColor.Ink, SceneColor.Ink.Mix(SceneColor.Red, 0));
        Assert.Equal(SceneColor.Red, SceneColor.Ink.Mix(SceneColor.Red, 1));
        Assert.NotEqual(SceneColor.Red, SceneColor.Ink.Mix(SceneColor.Red, 0.5));
    }

    [Fact]
    public void In_WhenTheColorIsTheDefaultOfItsType_Throws()
    {
        var error = Assert.Throws<InvalidOperationException>(() => default(SceneColor).In(Theme.Night));

        Assert.Contains("SceneColor.Ink", error.Message);
    }
}

namespace Covary.Animate.Tests;

public class ThemeTests
{
    [Fact]
    public void Theme_WhenNothingIsSaid_IsNight()
    {
        Assert.Equal(Theme.Night, new Theme());
        Assert.NotEqual(Theme.Night, Theme.Paper);
    }

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Theme_WhenASizeIsAboveZero_KeepsIt(double size)
    {
        var theme = Theme.Night with { TextSize = size, LineWidth = size };

        Assert.Equal((size, size), (theme.TextSize, theme.LineWidth));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1e-6)]
    [InlineData(-1e6)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Theme_WhenASizeIsNotAboveZero_Throws(double size)
    {
        Assert.Throws<ArgumentOutOfRangeException>("TextSize", () => Theme.Night with { TextSize = size });
        Assert.Throws<ArgumentOutOfRangeException>("LineWidth", () => Theme.Night with { LineWidth = size });
    }
}

using Covary.Numerics.Statistics;

namespace Covary.Numerics.Tests.Statistics;

public class SurvivalTimeTests
{
    [Fact]
    public void Create_WhenEventOrCensored_KeepsTheTimeAndWhichItWas()
    {
        Assert.Equal((5, true), (SurvivalTime.EventAt(5).Time, SurvivalTime.EventAt(5).IsEvent));
        Assert.Equal((5, false), (SurvivalTime.CensoredAt(5).Time, SurvivalTime.CensoredAt(5).IsEvent));
        Assert.NotEqual(SurvivalTime.EventAt(5), SurvivalTime.CensoredAt(5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1e-300)]
    [InlineData(1e300)]
    public void Create_WhenTimeIsZeroOrMore_Accepts(double time)
    {
        Assert.Equal(time, SurvivalTime.EventAt(time).Time);
        Assert.Equal(time, SurvivalTime.CensoredAt(time).Time);
    }

    [Theory]
    [InlineData(-1e-300)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Create_WhenTimeIsNegativeOrNotFinite_Throws(double time)
    {
        Assert.Throws<ArgumentOutOfRangeException>("time", () => SurvivalTime.EventAt(time));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => SurvivalTime.CensoredAt(time));
    }
}

using Covary.Animate.Graphs;

namespace Covary.Animate.Tests.Graphs;

public class LimitsTests
{
    private static readonly Limits Far = new((0, 100), "x");
    private static readonly Limits Near = new((10, 11), "x");

    [Fact]
    public void Lerp_ToCloser_ChangesTheWidthByTheSameFactorEachTime()
    {
        // from 100 to 1 is a factor of 10 for each half
        var halfway = Limits.Lerp(Far, Near, 0.5);

        Assert.Equal(10, halfway.Width, 1e-9);

        // 90 of the 99 are gone, so the left end has gone 90 / 99 of its 10 as well
        Assert.Equal(10 * 90 / 99.0, halfway.Min, 1e-9);
        Assert.Same(Far, Limits.Lerp(Far, Near, 0));
        Assert.Same(Near, Limits.Lerp(Far, Near, 1));
    }

    [Fact]
    public void Lerp_WithOneWidth_OnlyMoves()
    {
        var halfway = Limits.Lerp(new Limits((0, 0.3), "x"), new Limits((1, 1.3), "x"), 0.25);

        Assert.Equal((0.25, 0.55), (Math.Round(halfway.Min, 9), Math.Round(halfway.Max, 9)));
    }

    [Fact]
    public void FindMarks_OnTheWay_FadesTheOldOnesAndTheNewOnes()
    {
        // 0, 1, ..., 4 become 0, 0.5, 1, ..., 2. The labels are 0 and 1 in one, and 0.0 and 1.0 in the other
        var (wide, narrow) = (new Limits((0, 4), "x"), new Limits((0, 2), "x"));
        Assert.Equal(["0", "1", "2", "3", "4"], LabelsOf(wide));
        Assert.Equal(["0.0", "0.5", "1.0", "1.5", "2.0"], LabelsOf(narrow));

        // at the ends nothing jumps
        Assert.All(MarksAt(1e-9), it => Assert.Equal(it.Label.Length == 1 ? 1 : 0, it.Opacity, 1e-6));
        Assert.All(MarksAt(1 - 1e-9), it => Assert.Equal(it.Label.Length == 1 ? 0 : 1, it.Opacity, 1e-6));

        // and what is past an end is not there
        Assert.DoesNotContain("4", MarksAt(0.5).Select(it => it.Label));

        (string Label, double Opacity)[] MarksAt(double t) => [.. Limits.Lerp(wide, narrow, t)
            .FindMarks((_, _) => 1).Select(it => (it.Tick.Label, it.Opacity))];
    }

    [Fact]
    public void FindMarks_WhenAMarkIsAtAnEnd_FadesItInBeforeTheEndGetsThere()
    {
        // from 0 to 2 up to 0 to 4, so the 4 is outside of the axis until the very end
        var (narrow, wide) = (new Limits((0, 2), "x"), new Limits((0, 4), "x"));

        Assert.Equal([0, 0, 0.5], new[] { 0.5, 0.9, 0.978 }.Select(OpacityOfFour), (a, b) => Math.Abs(a - b) < 0.05);
        Assert.InRange(OpacityOfFour(1 - 1e-6), 0.9999, 1);
        Assert.Equal(1, OpacityOfFour(1));

        double OpacityOfFour(double t) => Limits.Lerp(narrow, wide, t).FindMarks((_, _) => 1)
            .SingleOrDefault(it => it.Tick.Value == 4).Opacity;
    }

    [Fact]
    public void FindMarks_SeenFromFurtherOff_FadesThoseThatGetTooClose()
    {
        // halfway from 1 to 4 the width is 2, so the old marks are half as far from each other as they should be. That
        // is in the middle between 0.3, where they are gone, and 0.7
        var near = Limits.Lerp(new Limits((0, 1), "x"), new Limits((0, 4), "x"), 0.5);
        var old = near.FindMarks((_, _) => 1).Where(it => it.Tick.Value is > 0 and < 1);
        Assert.All(old, it => Assert.Equal(0.5 * 0.5, it.Opacity, 1e-9));
        Assert.NotEmpty(old);

        // and halfway from 1 to 100 it is 10. Of the new marks only 0 is on the axis
        Assert.Equal(["0"], LabelsOf(Limits.Lerp(new Limits((0, 1), "x"), new Limits((0, 100), "x"), 0.5)));
    }

    [Fact]
    public void FindMarks_WithEverySecond_CountsFromZero()
    {
        var marks = new Limits((-3, 3), "x").FindMarks((_, _) => 2);

        Assert.Equal([-2, 0, 2], marks.Select(it => it.Tick.Value));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(double.NaN, 1)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(1e10, 1e10 + 1e-5)]
    public void Limits_WhenTheyDoNotGoUp_Throw(double min, double max) =>
        Assert.Throws<ArgumentException>("x", () => new Limits((min, max), "x"));

    [Theory]
    [InlineData(1e-7, 2e-7)]
    [InlineData(-1e6, 1e6)]
    [InlineData(1e10, 1e10 + 1)]
    public void Limits_OfAnySize_HaveSomeMarks(double min, double max) =>
        Assert.InRange(LabelsOf(new Limits((min, max), "x")).Length, 2, 7);

    private static string[] LabelsOf(Limits limits) =>
        [.. limits.FindMarks((_, _) => 1).Select(it => it.Tick.Label)];
}

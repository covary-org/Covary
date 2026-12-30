namespace Covary.Animate.Tests;

public class EasingTests
{
    // worked out by hand: Smooth(1/4) = 6/1024 - 15/256 + 10/64 = 106/1024
    public static TheoryData<Func<double, double>, double[]> ValuesAtEachQuarter => new()
    {
        { Easing.Smooth, [0, 0.103515625, 0.5, 0.896484375, 1] },
        { Easing.Linear, [0, 0.25, 0.5, 0.75, 1] },
        { Easing.SpeedUp, [0, 0.015625, 0.125, 0.421875, 1] },
        { Easing.SlowDown, [0, 0.578125, 0.875, 0.984375, 1] },
        { Easing.ThereAndBack, [0, 0.5, 1, 0.5, 0] },
    };

    [Theory]
    [MemberData(nameof(ValuesAtEachQuarter), DisableDiscoveryEnumeration = true)]
    public void Easing_AtEachQuarter_GivesTheValueWorkedOutByHand(Func<double, double> easing, double[] expected)
    {
        Assert.Equal(expected, new[] { 0, 0.25, 0.5, 0.75, 1 }.Select(easing));
    }

    [Fact]
    public void Smooth_AtBothEnds_HasNeitherSpeedNorAcceleration()
    {
        // near 0 it is 10t^3, so over a step of h it changes by about 10h^3. With speed that would be h, and with
        // acceleration h^2
        const double h = 1e-3;

        Assert.InRange(Easing.Smooth(h), 0, 10 * h * h * h);
        Assert.InRange(1 - Easing.Smooth(1 - h), 0, 10 * h * h * h);
    }
}

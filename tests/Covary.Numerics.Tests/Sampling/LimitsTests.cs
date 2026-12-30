using Covary.Numerics.Calculus;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Sampling;

namespace Covary.Numerics.Tests.Sampling;

public class LimitsTests
{
    [Theory]
    [InlineData(2, 5, 3)]
    [InlineData(0, double.MaxValue, 1e-5)]
    [InlineData(0, double.MaxValue, 1e-15)]
    [InlineData(0, double.MaxValue, 1e-300)]
    [InlineData(double.MinValue, 0, -0.1)]
    [InlineData(1e6, 1e6 + 1e-3, 1e6 + 1e-9)]
    [InlineData(-1e16, 0, -1e-5)] // measured from -1e16, it would be rounded to 0
    public void FromFree_AfterToFree_GivesTheSameValue(double lower, double upper, double x)
    {
        var limits = Limits.Checked([x], [lower], [upper]);

        // y is at most 1400, and doubles there are 2.3e-13 apart. e^y changes by that share of itself
        Assert.Equal(1, limits.FromFree(limits.ToFree([x]))[0] / x, 1e-12);
    }

    [Theory]
    [InlineData(273.15)]
    [InlineData(-9e6)]
    [InlineData(1e-6)]
    [InlineData(1e6)]
    [InlineData(0)]
    public void FromFree_WhenRoundingWouldReachTheLimit_IsTheNextDoubleInside(double limit)
    {
        const double none = double.PositiveInfinity;
        var (above, below) = (Math.BitIncrement(limit), Math.BitDecrement(limit));
        var limits = Limits.Checked(
            [limit + 1, limit - 1, limit + 1, limit - 1],
            lower: [limit, -none, limit, limit - 2], upper: [none, limit, limit + 2, limit]);

        // between two limits, y above 0 is on the side of the upper one
        foreach (var y in new[] { -800, -1e6, -none })
            Assert.Equal([above, below, above, below], limits.FromFree([y, y, y, -y]).ToArray());
    }

    [Fact]
    public void EvaluateAt_BesideALimit_FallsAsItDoesBesideZero()
    {
        // e^-(x - limit). Far down only the e^y is left, so the log density is y and its derivative is 1
        foreach (var limit in new[] { 0, 1e-6, 273.15, -1e6 })
        {
            var limits = Limits.Checked([limit + 1], [limit], upper: default);
            var density = limits.EvaluateAt(x => new(-(x[0] - limit), [-1]), [-60]);

            Assert.Equal(-60, density.Value, 1e-9);
            Assert.Equal(1, density.Gradient[0], 1e-9);
        }
    }

    [Theory]
    [InlineData(0, 1, 0.3, 0.3)]
    [InlineData(0, 1, 1.3, 0.7)]
    [InlineData(0, 1, 3.3, 0.7)]
    [InlineData(0, 1, -0.2, 0.2)]
    [InlineData(0, 1, -1.2, 0.8)]
    [InlineData(2, 5, 12, 4)] // 7 beyond 5, so down to 2, up to 5 and down again by 1
    [InlineData(0, double.PositiveInfinity, -3, 3)]
    [InlineData(double.NegativeInfinity, 5, 7, 3)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity, -3, -3)]
    [InlineData(0, double.MaxValue, -3, 3)]
    public void Reflect_WhenAValueIsBeyondALimit_ComesBackAsFar(double lower, double upper, double x, double inside)
    {
        var limits = Limits.Checked([inside], [lower], [upper]);

        Assert.Equal(inside, limits.Reflect([x])[0], 1e-14);
    }

    [Fact]
    public void Reflect_WhateverTheValue_IsInsideAndNeverOnALimit()
    {
        foreach (var (lower, upper) in new[] { (0.0, 1.0), (273.15, 274), (-1e6, -1e6 + 1e-6), (1e-6, 1e6) })
        {
            var limits = Limits.Checked([(lower + upper) / 2], [lower], [upper]);
            foreach (var x in new[] { lower, upper, 2 * upper - lower, 0, 1e-300, 1e10, -1e10, 1e300, -1e300 })
                Assert.True(limits.Reflect([x])[0] is var back && lower < back && back < upper, $"{x} came to {back}");
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 5)]
    [InlineData(-3, 4)]
    [InlineData(-1e6, 1e-3)]
    public void FromFree_WhenThereAreTwoLimits_IsTheLogisticFunctionBetweenThem(double lower, double upper)
    {
        var limits = Limits.Checked([(lower + upper) / 2], [lower], [upper]);
        var mirrored = Limits.Checked([-(lower + upper) / 2], [-upper], [-lower]);
        var tolerance = 1e-15 * (upper - lower);

        for (var y = -30.0; y <= 30; y += 0.25)
        {
            var x = limits.FromFree([y])[0];

            Assert.Equal(lower + (upper - lower) / (1 + Math.Exp(-y)), x, tolerance);
            Assert.Equal(-x, mirrored.FromFree([-y])[0], tolerance);
        }
    }

    [Theory]
    [InlineData(-1.9e12, 1.9e12, 1, true)]
    [InlineData(-2.1e12, 2.1e12, 1, false)]
    [InlineData(-1.9e9, double.PositiveInfinity, 1e-3, true)]
    [InlineData(-2.1e9, double.PositiveInfinity, 1e-3, false)]
    [InlineData(double.NegativeInfinity, 2.1e9, 1e-3, false)]
    [InlineData(-1e300, 5, 1, true)] // the nearer limit counts
    [InlineData(-5, 1e300, 1, true)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity, 1e-300, true)]
    public void CheckDistance_WhenASpreadIsBelow5E13OfTheDistance_Throws(
        double lower, double upper, double spread, bool isFine)
    {
        // the first unknown is fine in every case, so an error must name the second
        var limits = Limits.Checked([1, 0], [0, lower], [2, upper]);
        var error = Record.Exception(() => limits.CheckDistance([1, 0], [1, spread]));

        if (isFine) Assert.Null(error);
        else Assert.Contains("initialSpread[1] is ", Assert.IsType<ArgumentException>(error).Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void EvaluateAt_ForEveryKindOfLimit_HasTheGradientOfItsValue(double side)
    {
        // none, above 2, below 5, and from 2 to 5. A wrong gradient still gives the right draws, but far more slowly
        const double none = double.PositiveInfinity;
        var limits = Limits.Checked([3, 3, 3, 3], lower: [-none, 2, -none, 2], upper: [none, none, 5, 5]);
        static Evaluation<double> LogDensity(Vector<double> x) => new(-x.Dot(x) / 2, -x);

        // the last is nearer to 5, and then to 2
        Vector<double> y = [0.3, -0.4, 0.5, side * 0.6];
        var gradient = limits.EvaluateAt(LogDensity, y).Gradient;

        for (var i = 0; i < y.Length; i++)
        {
            const double distance = 1e-5;
            var (above, below) = (y[..], y[..]);
            above[i] += distance;
            below[i] -= distance;
            var change = limits.EvaluateAt(LogDensity, above).Value - limits.EvaluateAt(LogDensity, below).Value;

            Assert.Equal(change / (2 * distance), gradient[i], 1e-8);
        }
    }
}

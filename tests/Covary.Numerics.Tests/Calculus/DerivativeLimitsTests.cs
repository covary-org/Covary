using Covary.Numerics.Calculus;
using static Covary.Numerics.Tests.UnitSizes;

namespace Covary.Numerics.Tests.Calculus;

/// <summary>Derivative.At along rows of functions with a known slope, and both sides of what it accepts.</summary>
public class DerivativeLimitsTests
{
    // each with its derivative, at points where it bends gently over a step of 1
    private static readonly (string Name, Func<double, double> F, Func<double, double> Slope)[] Curves =
    [
        ("sin(x)", Math.Sin, Math.Cos),
        ("e^x", Math.Exp, Math.Exp),
        ("x^2", x => x * x, x => 2 * x),
        ("(x - 1)^2", x => (x - 1) * (x - 1), x => 2 * (x - 1)),
        ("x^3 - x", x => x * x * x - x, x => 3 * x * x - 1),
        ("e^(-x^2 / 2)", x => Math.Exp(-x * x / 2), x => -x * Math.Exp(-x * x / 2)),
        ("1 / (1 + e^-x)", x => 1 / (1 + Math.Exp(-x)), x => 1 / (2 + Math.Exp(x) + Math.Exp(-x))),
        ("x * sin(x)", x => x * Math.Sin(x), x => Math.Sin(x) + x * Math.Cos(x)),
        ("3x + 2", x => 3 * x + 2, _ => 3)
    ];

    [Fact]
    public void At_ForPlainCurvesInAnyUnits_FindsEverySlope()
    {
        // 0, 1 and 1% beside it hold flat points and slopes that are almost 0. None of these may be refused
        double[] places = [-3, -1, 0, 0.5, 1, 1.01, 2];

        foreach (var (name, f, slope) in Curves)
            foreach (var x in places)
                foreach (var (width, height) in UnitPairs)
                    foreach (var constant in new[] { 0, 1, 1000 })
                    {
                        var found = Derivative.At(
                            u => height * (constant + f(u / width)), x * width, largestStep: width);

                        // the constant rounds by 1e-13 at most, and a step of 1/8 or less makes about 100 times that
                        var error = Math.Abs(found * width / height - slope(x));
                        Assert.True(
                            error <= 1e-7 * Math.Abs(slope(x)) + 1e-14 * (100 * constant + 1000),
                            $"{name} + {constant} at {x:R}, units {width} and {height}: off by {error:R}");
                    }
    }

    [Theory]
    [InlineData(1e-6, 1e-6)]
    [InlineData(1e-7, 1e-5)]
    [InlineData(1e-8, 1e-5)]
    [InlineData(3e-9, 1e-4)]
    public void At_WhenAConstantIsFarLargerThanTheCurve_KeepsTheDigitsOfTheRemarks(double share, double tolerance)
    {
        // the constant makes the slope this share of f(x) / largestStep
        foreach (var (name, f, slope) in Curves)
            for (var x = -2.0; x <= 2; x += 0.125)
            {
                if (Math.Abs(slope(x)) < 0.05) continue;
                var constant = Math.Abs(slope(x)) / share;

                var found = Derivative.At(u => constant + f(u), x, largestStep: 1);

                Assert.True(
                    Math.Abs(found / slope(x) - 1) <= tolerance,
                    $"{name} + {constant:R} at {x}: {found:R}, not {slope(x):R}");
            }
    }

    [Fact]
    public void At_WhenThereIsNoDerivative_ThrowsInAnyUnits()
    {
        // corners, jumps on either side of x, and curves that are vertical at x. A slope beside them must not hide it
        Func<double, double>[] shapes =
        [
            Math.Abs,
            d => Math.Max(0, d),
            d => d < 0 ? 0 : 1,
            d => d <= 0 ? 0 : 1,
            Math.Cbrt,
            d => Math.Sqrt(Math.Abs(d))
        ];

        foreach (var shape in shapes)
            foreach (var x in new[] { 0, 1, -3, 1000.0 / 3 })
                foreach (var (width, height) in UnitPairs)
                    foreach (var slope in new[] { 0, 1, 100 })
                        foreach (var constant in new[] { 0, 1e4 })
                        {
                            Assert.Throws<CalculationException>(() => Derivative.At(
                                u => height * (constant + slope * (u / width) + shape((u - x * width) / width)),
                                x * width,
                                width));
                        }
    }

    [Fact]
    public void At_WhenACornerIsTiny_IgnoresItBelowTheAccuracyOnly()
    {
        foreach (var (width, height) in UnitPairs)
        {
            // the slopes on the two sides are 2 * bend apart, and may differ by 1e-7 of the steeper one
            double Found(double bend) =>
                Derivative.At(u => height * (u / width + bend * Math.Abs(u / width)), 0, largestStep: width);

            Assert.Equal(1, Found(4e-8) * width / height, 1e-7);
            Assert.Throws<CalculationException>(() => Found(6e-8));
        }
    }

    [Fact]
    public void At_WhenRoundingLeavesFourDigits_AnswersInAnyUnits()
    {
        foreach (var (width, height) in UnitPairs)
        {
            // for a step of 1/8 rounding can move this slope by 80 epsilons = 1.8e-14, which is 1e-4 of 1.8e-10
            double Found(double slope) =>
                Derivative.At(u => height * (1 + slope * (u / width)), 0, largestStep: width) * width / height;

            Assert.Equal(1.8e-10, Found(1.8e-10), 1.8e-14);
            Assert.Throws<CalculationException>(() => Found(1.7e-10));
        }
    }

    [Theory]
    [InlineData(1e6, 0, 3e-7)]
    [InlineData(-1e6, 0, 3e-7)]
    [InlineData(1e7, 0, 3e-6)]
    [InlineData(3e7, 0, 1e-5)]
    [InlineData(1e10, 24, 0)]
    public void At_WhenFRoundsAnXFarFromZero_KeepsTheDigitsThatItLeaves(double turns, int refused, double tolerance)
    {
        // sin(2 * pi * t) has the derivative 2 * pi * cos(2 * pi * t), and whole turns do not change it. But 2 * pi * t
        // is rounded by up to 4e-10 at t = 1e6, and dividing that by a step of 1/100 leaves 6 or 7 digits
        foreach (var turn in Units)
        {
            var throws = 0;
            for (var i = 0; i < 24; i++)
            {
                // not at a crest, where the slope is 0 and has no digits to keep
                var t = turns + (i + 0.5) / 24;
                try
                {
                    var found = Derivative.At(u => Math.Sin(2 * Math.PI * (u / turn)), t * turn, 0.16 * turn) * turn;
                    Assert.Equal(Math.Cos(2 * Math.PI * (t - turns)), found / (2 * Math.PI), tolerance);
                }
                catch (CalculationException error)
                {
                    Assert.Contains("ount x from a point nearby", error.Message);
                    throws++;
                }
            }

            Assert.Equal(refused, throws);
        }
    }

    [Fact]
    public void At_WhenFSubtractsAStartExactly_KeepsAllDigitsFarFromZero()
    {
        // seconds since 1970, where doubles are 2.4e-7 apart. t - start is exact, so nothing is lost
        const double start = 1.7e9;
        foreach (var largestStep in new[] { 1, 0.1, 0.01 })
            for (var i = -8; i <= 8; i++)
            {
                var found = Derivative.At(t => Math.Exp(t - start), start + i / 8.0, largestStep);
                Assert.Equal(1, found / Math.Exp(i / 8.0), 1e-7);
            }
    }

    [Fact]
    public void At_WhenAWaveFarFromZeroHasNoSlope_Throws()
    {
        // rounding x moves this wave by 4e-10, and each of these moves it by more
        Func<double, double>[] shapes =
        [
            Math.Abs,
            d => 1e-4 * Math.Abs(d),
            d => d < 0 ? 0 : 1e-7,
            d => 1e-6 * Math.Cbrt(d),
            d => 1e-7 * Math.Sin(1e7 * d * d + 1e4 * d)
        ];

        foreach (var shape in shapes)
            for (var i = 0; i < 48; i++)
            {
                var x = 1e6 + (i + 0.5) / 48;
                Assert.Throws<CalculationException>(
                    () => Derivative.At(t => Math.Sin(2 * Math.PI * t) + shape(t - x), x, largestStep: 0.16));
            }
    }

    [Fact]
    public void HessianAt_WhenAnEntryShouldBeZero_IgnoresACornerBelowItsAccuracyOnly()
    {
        foreach (var unit in Units)
        {
            // f = (x^2 + y^2) / 2 + bend * |x| * y, where y has a unit of its own. The diagonal is 1 and 1 / unit^2
            // the derivative along y has a corner in x, with the slopes -bend and bend. They may be 1e-10 apart
            double Entry(double bend) => Hessian.At(
                v => (v[0] * v[0] + v[1] / unit * (v[1] / unit)) / 2 + bend * Dual.Abs(v[0]) * (v[1] / unit),
                [0, 0],
                largestStep: 1)[1, 0] * unit;

            Assert.Equal(0, Entry(4e-11), 1e-10);
            Assert.Throws<CalculationException>(() => Entry(6e-11));
        }
    }
}

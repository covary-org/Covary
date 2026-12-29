using Covary.Numerics.Regression;
using Covary.Tests;
using QuickCheck;

namespace Covary.Numerics.Tests.Regression;

public class NonlinearRegressionKnownFaults
{
    // y = curve written as curve - y = 0, where both have a constant that is large beside the height. Fit cannot see
    // how that rounds, and its remarks say so
    [Fact]
    public void Fit_WhenALargeConstantCancelsInsideTheCurve_FindsTheCurve() =>
        Property.ForAll(LargeConstant, curve =>
        {
            var (x, y, rate) = (curve.X(), curve.Y(), curve.Truth()[1]);
            double[] numbers = [.. y.Select((_, i) => (double)i)];

            var fit = NonlinearRegression.Fit(
                numbers, new double[y.Length], (i, p) => curve.At(x[(int)i], p) - y[(int)i], curve.Start());

            Assert.Equal(rate, fit.Parameters[1], 0.01 * rate);
        }).CountAtNight(usual: 0.1);

    [Fact]
    public void Fit_WhenALargeConstantCancelsAndPointsAreFlat_Refuses() =>
        Property.ForAll(LargeConstant, curve => Assert.Throws<CalculationException>(() =>
            NonlinearRegression.Fit(
                curve.X(), new double[curve.Points.Length], (x, p) => curve.At(x, p) - curve.Constant * curve.UnitY,
                curve.Start()))).CountAtNight(usual: 1);

    private static Generator<HardCurve> LargeConstant { get; } = HardCurve.Draw(mostNoise: 0)
        .Where(curve => Math.Abs(curve.Constant) >= 1e4).Select(curve => curve with { IsConstantKnown = true });
}

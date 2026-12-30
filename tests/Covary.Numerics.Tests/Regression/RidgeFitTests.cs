using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Predictions;
using Covary.Numerics.Regression;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression;

/// <summary>Fits whose slopes are pulled towards 0, for a line, a yes or no, and counts.</summary>
public class RidgeFitTests
{
    private const double Tiny = 1e-12;

    // ----- by hand ------

    [Theory]
    [InlineData(1e-6)]
    [InlineData(0.1)]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(1e6)]
    [InlineData(1e300)]
    public void LinearFit_WhenTheInputIsStandardized_MultipliesTheSlopeByAKnownShare(double penalty)
    {
        // the closest line to (0, 1), (1, 2) and (2, 6) is 0.5 + 2.5 * x, and passes through the means, (1, 3)
        // with n = 3 points the penalty multiplies the slope by (n - 1) / (n - 1 + penalty), whatever the units
        var share = 2 / (2 + penalty);
        foreach (var (unit, start) in new[] { (1.0, 0.0), (1e-6, 0), (1e6, 0), (1, 1e10), (-3, 5) })
        {
            var fit = LinearRegression.FitRidge(
                [start, start + unit, start + 2 * unit], [1, 2, 6], penalty, standardize: true);

            Assert.Equal(1, fit.Slopes[0] * unit / (2.5 * share), Tiny);
            Assert.Equal(3, fit.Predict(start + unit), Tiny);
            Assert.Equal(3 + 2.5 * share, fit.Predict(start + 2 * unit), Tiny);
        }
    }

    [Fact]
    public void LinearFit_WhenTheInputIsNotStandardized_AddsThePenaltyToTheSumOfSquares()
    {
        // from the means, x is -1, 0, 1 and y is -2, -1, 3, so the slope is 5 / (2 + penalty). In half the units it is
        // 10 / (8 + penalty): a change of units changes the line
        var fit = LinearRegression.FitRidge([0, 1, 2], [1, 2, 6], penalty: 3, standardize: false);
        AssertClose([1], fit.Slopes, Tiny);
        Assert.Equal(2, fit.Intercept, Tiny);

        fit = LinearRegression.FitRidge([0, 2, 4], [1, 2, 6], penalty: 2, standardize: false);
        AssertClose([1], fit.Slopes, Tiny);
    }

    [Fact]
    public void LinearFit_WithErrors_WeighsThemAgainstThePenalty()
    {
        // an error of 2 divides each square by 4, and that is the same as 4 times the penalty
        double[] errors = [2, 2, 2];
        var fit = LinearRegression.FitRidge([0, 1, 2], [1, 2, 6], 0.75, standardize: false, errors);

        AssertClose([1], fit.Slopes, Tiny);
    }

    [Theory]
    [InlineData(1e-3)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(12)]
    public void LogisticFit_WhenXSeparatesYesFromNo_StillHasASlope(double slope)
    {
        // a no at -1 and a yes at 1. By symmetry the intercept is 0, and each point pushes the slope up by 1 - p, for
        // p = 1 / (1 + e^-slope). So the penalty that ends at this slope is 2 * (1 - p) / slope
        var penalty = 2 / (1 + Math.Exp(slope)) / slope;
        var fit = LogisticRegression.FitRidge([-1, 1], [false, true], penalty, standardize: false);

        Assert.Equal(1, fit.Slopes[0] / slope, 1e-9);
        Assert.Equal(0, fit.Intercept, 1e-9);
        Assert.Equal(1, fit.Predict(1) * (1 + Math.Exp(-slope)), 1e-9);

        // x has a standard deviation of root(2)
        fit = LogisticRegression.FitRidge([-1, 1], [false, true], penalty / 2, standardize: true);
        Assert.Equal(1, fit.Slopes[0] / slope, 1e-9);

        // each point 5 times pushes 5 times as hard
        fit = LogisticRegression.FitRidge([-1, 1], [false, true], 5 * penalty, standardize: false, [5, 5]);
        Assert.Equal(1, fit.Slopes[0] / slope, 1e-9);
    }

    [Theory]
    [InlineData(1e-3)]
    [InlineData(1)]
    [InlineData(12)]
    public void PoissonFit_WhenOneCountIsZeroAndTheOtherIsNot_StillHasASlope(double slope)
    {
        // counts of 0 and 6 at 0 and 1. The two means add up to 6 and have the ratio e^slope, so the second is m, and
        // pushes the slope up by 6 - m
        var mean = 6 / (1 + Math.Exp(-slope));
        var penalty = 6 / (1 + Math.Exp(slope)) / slope;
        var fit = PoissonRegression.FitRidge([0, 1], [0, 6], penalty, standardize: false);

        Assert.Equal(1, fit.Slopes[0] / slope, 1e-9);
        Assert.Equal(1, fit.Predict(1) / mean, 1e-9);
        Assert.Equal(1, Math.Exp(fit.Intercept) / (mean / Math.Exp(slope)), 1e-8);

        // twice the exposure at both points halves the rate, and leaves the slope
        double[] exposures = [2, 2];
        fit = PoissonRegression.FitRidge([0, 1], [0, 6], penalty, standardize: false, exposures);
        Assert.Equal(1, fit.Slopes[0] / slope, 1e-9);
        Assert.Equal(1, fit.Predict(1) / (mean / 2), 1e-9);
    }

    // ----- where a plain fit has no answer ------

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Fit_WhenOneInputIsACopy_SharesTheSlope(double penalty)
    {
        // two copies with the slope b each count as one input with 2 * b, and the penalty is 2 * b^2. So
        // b = 5 / (2 * 2 + penalty), where 5 and 2 are the sums of x * y and x^2 from the means
        var twice = Matrix<double>.FromColumns([0, 1, 2], [0, 1, 2]);
        var fit = LinearRegression.FitRidge(twice, [1, 2, 6], penalty, standardize: false);
        var share = 5 / (4 + penalty);
        AssertClose([1, 1], [fit.Slopes[0] / share, fit.Slopes[1] / share], 1e-9);

        var curve = LogisticRegression.FitRidge(twice, [false, true, true], penalty, standardize: true);
        Assert.Equal(1, curve.Slopes[0] / curve.Slopes[1], 1e-7);
        var counts = PoissonRegression.FitRidge(twice, [1, 2, 6], penalty, standardize: true);
        Assert.Equal(1, counts.Slopes[0] / counts.Slopes[1], 1e-7);
    }

    [Fact]
    public void Fit_WithMoreInputsThanPoints_GoesAlongTheDifferenceOfThePoints()
    {
        // two points d = (3, 0, 4) apart, and y is 2 higher at the second. Any slope across d only costs, so the slopes
        // are c * d. From the means, y is -1 and 1, and the line is c * d^2 / 2 = 12.5 * c each way
        // the lowest 2 * (1 - 12.5 * c)^2 + 5 * 25 * c^2 is at c = 25 / (312.5 + 125) = 2 / 35
        var x = Matrix<double>.From([[1, 7, 0], [4, 7, 4]]);
        var fit = LinearRegression.FitRidge(x, [10, 12], penalty: 5, standardize: false);

        AssertClose([6.0 / 35, 0, 8.0 / 35], fit.Slopes, Tiny);
        Assert.Equal(11 + 12.5 * 2 / 35, fit.Predict([4, 7, 4]), Tiny);
    }

    [Theory]
    [InlineData(1e-3)]
    [InlineData(1)]
    [InlineData(12)]
    public void PoissonFit_WithMoreInputsThanPointsAndACountOfZero_GoesAlongTheirDifference(double difference)
    {
        // two points d = (3, 0, 4) apart, with counts of 0 and 6. The slopes are c * d, and the line differs by 25 * c
        // the means add up to 6, and 6 less the second pushes c up. The penalty that ends there is that over c
        var c = difference / 25;
        var x = Matrix<double>.From([[1, 7, 0], [4, 7, 4]]);
        var penalty = 6 / (1 + Math.Exp(difference)) / c;
        var fit = PoissonRegression.FitRidge(x, [0, 6], penalty, standardize: false);

        AssertClose([1, 0, 1], [fit.Slopes[0] / (3 * c), fit.Slopes[1], fit.Slopes[2] / (4 * c)], 1e-9);
        Assert.Equal(1, fit.Predict([4, 7, 4]) * (1 + Math.Exp(-difference)) / 6, 1e-9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(38.4)]
    [InlineData(-1e10)]
    public void Fit_WhenAnInputNeverChanges_GivesItNoSlope(double value)
    {
        double[] constant = [value, value, value];
        var x = Matrix<double>.FromColumns([0, 1, 2], constant);
        foreach (var standardize in new[] { true, false })
        {
            RidgeFit[] fits =
            [
                LinearRegression.FitRidge(x, [1, 2, 6], 2, standardize),
                LogisticRegression.FitRidge(x, [false, true, true], 2, standardize),
                PoissonRegression.FitRidge(x, [1, 2, 6], 2, standardize),
            ];
            foreach (var fit in fits) Assert.Equal(0, fit.Slopes[1], 1e-20);

            Assert.Equal(5.0 / 4, fits[0].Slopes[0], Tiny);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(38.4)]
    [InlineData(-1e10)]
    public void PoissonFit_WhenAnInputNeverChangesAndACountIsZero_GivesItNoSlope(double value)
    {
        // counts of 0 and 6 at 0 and 1. The means add up to 6 and have the ratio e^2, and 6 less the second is what
        // the penalty holds at a slope of 2. The points twice, so that there are more of them than coefficients
        var x = Matrix<double>.FromColumns([0, 1, 0, 1], [value, value, value, value]);
        var penalty = 2 * 6 / (1 + Math.Exp(2)) / 2;
        var fit = PoissonRegression.FitRidge(x, [0, 6, 0, 6], penalty, standardize: false);

        Assert.Equal(2, fit.Slopes[0], 1e-9);
        Assert.Equal(0, fit.Slopes[1], 1e-20);
        Assert.Equal(6 / (1 + Math.Exp(-2)), fit.Predict([1, value]), 1e-9);
    }

    [Fact]
    public void LinearFit_OfASinglePoint_IsFlat()
    {
        foreach (var standardize in new[] { true, false })
        {
            var fit = LinearRegression.FitRidge([4], [7], 1, standardize);
            Assert.Equal((7, 0), (fit.Intercept, fit.Slopes[0]));
        }

        // without inputs there is nothing to pull
        Assert.Equal(3, LinearRegression.FitRidge(new Matrix<double>(3, 0), [1, 2, 6], 1, true).Intercept, Tiny);
    }

    // ----- against mpmath ------

    // from Newton's method on the objective itself, with 50 digits: the intercept, the slopes and the mean of y at
    // (4.5, 0.5, 30)
    [Theory]
    [InlineData("line", true, false,
        1.79832990555563, 0.634018495042318, 1.91663296322025, -0.00419672497360291, 5.4838278656481)]
    [InlineData("line", true, true,
        1.4981751089574, 0.554975427478715, 2.00507346990855, 0.0201958617574767, 5.60397712029019)]
    [InlineData("line", false, false,
        0.853272237730161, 0.848603175234345, 0.452012180078944, 0.0202405968644057, 5.50521052225635)]
    [InlineData("line", false, true,
        -1.61877738474026, 0.847466675080326, 0.236010806918863, 0.122106975055251, 5.97603730823818)]
    [InlineData("yes or no", true, false,
        2.28781785988038, 0.137940720596868, 0.45730810572453, -0.10781227928537, 0.475728286360609)]
    [InlineData("yes or no", true, true,
        2.10657579102028, 0.172572716990184, 0.614765238866564, -0.0818930679916437, 0.675626241009748)]
    [InlineData("yes or no", false, false,
        7.58089212111793, 0.274276082168194, 0.0447596364311583, -0.300473094620292, 0.455944907464841)]
    [InlineData("yes or no", false, true,
        5.64943072345759, 0.335086004121778, 0.0779712054388036, -0.213490413546153, 0.688172833772044)]
    [InlineData("counts", true, false,
        0.171047874450248, 0.266280439753559, 0.508079600633728, -0.00557240666084703, 4.28953121824457)]
    [InlineData("counts", true, true,
        1.37823702473957, 0.166886251386173, 0.457038229028504, -0.0476895285740843, 2.52706465377591)]
    [InlineData("counts", false, false,
        0.0140528500666241, 0.287293344971741, 0.243943473515403, 0.00056919007424884, 4.24575789210035)]
    [InlineData("counts", false, true,
        1.44654765210215, 0.158542477464791, 0.203561760189449, -0.0432473302286107, 2.62308150586433)]
    public void Fit_OfSeveralInputs_AgreesWithMpmath(
        string kind, bool standardize, bool hasLists, double intercept, double b0, double b1, double b2, double mean)
    {
        var x = Matrix<double>.FromColumns(
            [1, 2, 3, 4, 5, 6, 7, 8], [0.2, 0.9, 0.1, 0.7, 0.3, 0.8, 0.6, 0.4], [30, 28, 35, 31, 22, 29, 33, 25]);
        double[]? second = hasLists ? [1, 2, 1, 0.5, 1.5, 1, 3, 2] : null;
        int[]? repeats = hasLists ? [1, 3, 0, 2, 1, 1, 4, 2] : null;
        var fit = kind switch
        {
            "line" => LinearRegression.FitRidge(
                x, [2.1, 3.9, 3.2, 5.8, 5.1, 7.7, 7.9, 8.2], 2.5, standardize, second, repeats),
            "yes or no" => LogisticRegression.FitRidge(
                x, [false, true, false, false, true, false, true, true], 2.5, standardize, repeats),
            _ => PoissonRegression.FitRidge(x, [1, 3, 2, 5, 4, 6, 9, 12], 2.5, standardize, second, repeats),
        };

        Assert.Equal(intercept, fit.Intercept, 1e-9);
        AssertClose([b0, b1, b2], fit.Slopes, 1e-10);
        Assert.Equal(mean, fit.Predict([4.5, 0.5, 30]), 1e-10);
    }

    // ----- between a plain fit and a flat one ------

    [Fact]
    public void Fit_AsThePenaltyFallsOrGrows_GoesToThePlainFitOrToFlat()
    {
        var random = new Random(3);
        var x = Matrix<double>.Create(40, 3, (_, j) => (j + 1) * random.NextDouble());
        double[] y = [.. Enumerable.Range(0, 40).Select(i => 2 + x[i, 0] - x[i, 2] + random.NextDouble())];
        bool[] answers = [.. y.Select(value => value + random.NextDouble() > 2)];
        int[] counts = [.. y.Select(value => (int)(3 * value * random.NextDouble()))];
        var (line, curve, rate) = (
            LinearRegression.Fit(x, y), LogisticRegression.Fit(x, answers), PoissonRegression.Fit(x, counts));

        // the slopes go up to the plain ones and never past them in total, and a tiny penalty may not be refused
        // where the inputs are independent
        foreach (var standardize in new[] { true, false })
        {
            foreach (var penalty in new[] { 1e-300, 1e-30, 1e-11 })
            {
                AssertClose(line.Slopes, LinearRegression.FitRidge(x, y, penalty, standardize).Slopes, 1e-9);
                AssertClose(curve.Slopes, LogisticRegression.FitRidge(x, answers, penalty, standardize).Slopes, 1e-8);
                AssertClose(rate.Slopes, PoissonRegression.FitRidge(x, counts, penalty, standardize).Slopes, 1e-8);
            }

            foreach (var penalty in new[] { 1e11, 1e30, 1e300 })
            {
                double[] flat = [0, 0, 0], middle = [.. Enumerable.Range(0, 3).Select(j => x.Column(j).AsSpan()[0])];
                var fits = new[]
                {
                    (LinearRegression.FitRidge(x, y, penalty, standardize), y.Average()),
                    (LogisticRegression.FitRidge(x, answers, penalty, standardize), answers.Average(a => a ? 1 : 0)),
                    (PoissonRegression.FitRidge(x, counts, penalty, standardize), counts.Average()),
                };
                foreach (var (fit, mean) in fits)
                {
                    AssertClose(flat, fit.Slopes, 1e-8);
                    Assert.Equal(mean, fit.Predict(middle), 1e-8);
                }
            }
        }
    }

    [Fact]
    public void LinearFit_ForKnownNoise_IsTheMeanOfTheBayesianPosterior()
    {
        // a prior N(0, d^2) for a slope and noise of s is ridge with the penalty s^2 / d^2. The Bayesian line finds s
        // from the points, and with 4,000 of them it is known to about 1%
        var random = new Random(8);
        var noise = Normal.Standard;
        var x = Matrix<double>.Create(4000, 2, (_, _) => random.NextDouble());
        double[] y = [.. Enumerable.Range(0, 4000).Select(i => 1 + 2 * x[i, 0] - x[i, 1] + 3 * noise.Sample(random))];
        var prior = Normal.FromStandardDeviation(0, 0.2);

        var bayes = BayesianLinearRegression.Fit(x, y, [prior, prior]);
        var penalty = Math.Pow(bayes.NoiseStandardDeviation / 0.2, 2);
        var fit = LinearRegression.FitRidge(x, y, penalty, standardize: false);

        AssertClose([bayes.Slope(0).Mean, bayes.Slope(1).Mean], fit.Slopes, 1e-3);
        Assert.True(Math.Abs(LinearRegression.Fit(x, y).Slopes[0] - fit.Slopes[0]) > 0.3, "the prior has to pull");
    }

    // ----- repeats and units ------

    [Fact]
    public void Fit_WithRepeats_AgreesWithTheRowsWrittenOut()
    {
        var random = new Random(1);
        for (var trial = 0; trial < 100; trial++)
        {
            var x = Matrix<double>.Create(random.Next(3, 12), random.Next(1, 5), (_, _) => random.Next(-2, 3));
            int[] repeats = [2, 1, .. Enumerable.Range(2, x.Rows - 2).Select(_ => random.Next(5))];
            int[] rows = [.. repeats.Index().SelectMany(row => Enumerable.Repeat(row.Index, row.Item))];
            var written = Matrix<double>.Create(rows.Length, x.Columns, (k, j) => x[rows[k], j]);
            double[] y = [.. repeats.Select(_ => random.NextDouble())];
            double[] second = [.. repeats.Select(_ => 0.2 + random.NextDouble())];
            bool[] answers = [true, false, .. Enumerable.Range(2, x.Rows - 2).Select(_ => random.Next(2) == 0)];
            int[] counts = [.. repeats.Select(_ => random.Next(1, 6))];
            var penalty = Math.Pow(10, random.Next(-2, 3));
            var standardize = trial % 2 == 0;

            AssertSame(
                LinearRegression.FitRidge(written, Rows(y), penalty, standardize, Rows(second)),
                LinearRegression.FitRidge(x, y, penalty, standardize, second, repeats));
            AssertSame(
                LogisticRegression.FitRidge(written, Rows(answers), penalty, standardize),
                LogisticRegression.FitRidge(x, answers, penalty, standardize, repeats));
            AssertSame(
                PoissonRegression.FitRidge(written, Rows(counts), penalty, standardize, Rows(second)),
                PoissonRegression.FitRidge(x, counts, penalty, standardize, second, repeats));

            T[] Rows<T>(T[] values) => [.. rows.Select(i => values[i])];
        }

        static void AssertSame(RidgeFit expected, RidgeFit actual)
        {
            Assert.Equal(expected.Intercept, actual.Intercept, 1e-9);
            AssertClose(expected.Slopes, actual.Slopes, 1e-9);
        }
    }

    [Fact]
    public void Fit_WhenStandardized_DoesNotDependOnTheUnits()
    {
        double[] x = [1, 2, 3, 4, 5, 6], other = [2, 1, 4, 3, 6, 5.5], y = [3, 1, 4, 1, 5, 9];
        bool[] answers = [false, true, false, true, true, true];
        int[] counts = [3, 1, 4, 1, 5, 9];
        RidgeFit[] Fits(double unit, double start, bool standardize)
        {
            var inputs = Matrix<double>.FromColumns([.. x.Select(value => start + unit * value)], other);
            return
            [
                LinearRegression.FitRidge(inputs, y, 1, standardize),
                LogisticRegression.FitRidge(inputs, answers, 1, standardize),
                PoissonRegression.FitRidge(inputs, counts, 1, standardize),
            ];
        }

        foreach (var (unit, start) in new[] { (1e-6, 0.0), (1e6, 0), (1, 1e6), (1000, -1e9) })
        {
            foreach (var (expected, actual) in Fits(1, 0, true).Zip(Fits(unit, start, true)))
            {
                AssertClose(expected.Slopes, [actual.Slopes[0] * unit, actual.Slopes[1]], 1e-8);
                Assert.Equal(expected.Predict([3.5, 3]), actual.Predict([start + 3.5 * unit, 3]), 1e-8);
            }
        }

        // without it, x in thousandths needs a slope a thousand times larger, and is as good as left out
        foreach (var fit in Fits(0.001, 0, false)) Assert.Equal(0, fit.Slopes[0] * 0.001, 1e-4);
    }

    // ----- what it refuses ------

    [Theory]
    [InlineData(1e-6, 0, true, 1e-15, 1e-9)]
    [InlineData(1, 0, true, 1e-15, 1e-9)]
    [InlineData(1e6, 0, true, 1e-15, 1e-9)]
    [InlineData(1, 1e3, true, 1e-14, 1e-7)]
    [InlineData(1, 1e6, true, 1e-11, 1e-4)]
    [InlineData(1e6, 0, false, 1e-3, 1e3)]
    public void Fit_WhenInputsDependOnEachOther_NeedsMoreThanRoundingToShareTheSlope(
        double unit, double start, bool standardize, double tooSmall, double enough)
    {
        // the second input varies 1.8 times as much. If they are standardised, both move the line equally far, so its
        // slope is 1.8 times smaller. Otherwise the slopes go along (1, 1.8), the shortest way to the same line
        var ratio = standardize ? 1.8 : 1 / 1.8;
        double[] celsius = [.. Enumerable.Range(0, 10).Select(i => start + unit * i)];
        var x = Matrix<double>.FromColumns(celsius, [.. celsius.Select(value => 32 * unit + 1.8 * value)]);
        double[] y = [.. Enumerable.Range(0, 10).Select(i => i + (i % 2) * 0.1)];
        bool[] answers = [.. y.Select((_, i) => i is 3 or > 4)];
        int[] counts = [1, 1, 1, 3, 2, 4, 8, 7, 9, 12];
        Func<double, RidgeFit>[] fits =
        [
            penalty => LinearRegression.FitRidge(x, y, penalty, standardize),
            penalty => LogisticRegression.FitRidge(x, answers, penalty, standardize),
            penalty => PoissonRegression.FitRidge(x, counts, penalty, standardize),
        ];

        foreach (var fit in fits)
        {
            foreach (var penalty in new[] { enough, 1e3 * enough, 1e6 * enough })
            {
                var slopes = fit(penalty).Slopes;
                Assert.Equal(ratio, slopes[0] / slopes[1], 0.001);
            }

            foreach (var penalty in new[] { tooSmall, 1e-20, 1e-300 })
            {
                var error = Assert.Throws<CalculationException>(() => fit(penalty));
                if (penalty == tooSmall) Assert.Contains($"penalty of {penalty}", error.Message);
            }
        }
    }

    [Fact]
    public void LogisticFit_WhenSeparatedAndThePenaltyIsTiny_AnswersOrBlamesThePenalty()
    {
        // the first input separates yes from no in each of the 100 samples. The summary promises an answer from 1e-7 up
        var random = new Random(6);
        var refused = 0;
        for (var trial = 0; trial < 100; trial++)
        {
            var x = Matrix<double>.Create(20, 2, (i, j) => (j == 0 ? i - 9.5 : 0) + random.NextDouble() / 2);
            bool[] y = [.. Enumerable.Range(0, 20).Select(i => i > 9)];

            Assert.Equal(1, LogisticRegression.FitRidge(x, y, 1e-7, standardize: true).Predict([10, 0]), 1e-5);
            try
            {
                LogisticRegression.FitRidge(x, y, 1e-15, standardize: true);
            }
            catch (CalculationException error)
            {
                Assert.Contains("the penalty too small", error.Message);
                refused++;
            }
        }

        Assert.InRange(refused, 1, 100);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Fit_WhenThePenaltyCannotBe_SaysSo(double penalty)
    {
        AssertEachThrows<ArgumentOutOfRangeException>(
            "penalty",
            () => LinearRegression.FitRidge([0, 1, 2], [1, 2, 6], penalty, true),
            () => LogisticRegression.FitRidge([0, 1, 2], [true, false, true], penalty, true),
            () => PoissonRegression.FitRidge([0, 1, 2], [1, 2, 6], penalty, true));
    }

    [Fact]
    public void Fit_WhenAListIsEmpty_DoesNotTakeItForNone()
    {
        AssertEachThrows<ArgumentException>(
            "repeats",
            () => LinearRegression.FitRidge([0, 1, 2], [1, 2, 6], 1, true, repeats: []),
            () => LogisticRegression.FitRidge([0, 1, 2], [true, false, true], 1, true, []),
            () => PoissonRegression.FitRidge([0, 1, 2], [1, 2, 6], 1, true, repeats: []));
        AssertEachThrows<ArgumentException>(
            "standardErrors", () => LinearRegression.FitRidge([0, 1, 2], [1, 2, 6], 1, true, []));
        AssertEachThrows<ArgumentException>(
            "exposures", () => PoissonRegression.FitRidge([0, 1, 2], [1, 2, 6], 1, true, []));

        double[] none = [];
        AssertEachThrows<ArgumentException>("x", () => LinearRegression.FitRidge(none, [], 1, true));
        AssertEachThrows<ArgumentException>("x", () => LogisticRegression.FitRidge(none, [], 1, true));
        AssertEachThrows<ArgumentException>("x", () => PoissonRegression.FitRidge(none, [], 1, true));
    }

    [Fact]
    public void Fit_WhenYSaysNothing_HasNoIntercept()
    {
        // the intercept is not pulled, so with one answer alone, or only zeros, it would have no end
        AssertEachThrows<ArgumentException>(
            "y",
            () => LogisticRegression.FitRidge([0, 1, 2], [true, true, true], 1, true),
            () => LogisticRegression.FitRidge([0, 1, 2], [true, false, true], 1, true, [1, 0, 1]),
            () => PoissonRegression.FitRidge([0, 1, 2], [0, 0, 0], 1, true));
    }

    private static void AssertEachThrows<T>(string parameter, params Action[] fits) where T : ArgumentException
    {
        foreach (var fit in fits) Assert.Throws<T>(parameter, fit);
    }

    // ----- what a caller does with it ------

    [Fact]
    public void Slopes_WhenTheCallerChangesThem_LeavePredictAsItWas()
    {
        var x = Matrix<double>.FromColumns([0, 1, 2]);
        var fit = LinearRegression.FitRidge(x, [1, 2, 6], 3, standardize: false);
        fit.Slopes[0] = 100;

        Assert.Equal(4, fit.Predict(2), Tiny);
        Assert.Throws<ArgumentException>("x", () => fit.Predict([1, 2]));
        Assert.Throws<ArgumentException>("x", () => fit.Predict(double.NaN));
    }

    [Fact]
    public void CrossValidation_OfSeveralPenalties_ChoosesOneInTheMiddle()
    {
        // 25 inputs for 60 points, and only the first two matter. The plain fit follows the noise, and a large penalty
        // leaves nothing
        var random = new Random(4);
        var noise = Normal.Standard;
        var x = Matrix<double>.Create(60, 25, (_, _) => noise.Sample(random));
        bool[] defaulted =
            [.. Enumerable.Range(0, 60).Select(i => x[i, 0] - x[i, 1] + noise.Sample(random) > 0)];

        double LogLoss(double penalty)
        {
            var p = CrossValidation.Predict(x, defaulted, folds: 10, new Random(1),
                (x, y) => LogisticRegression.FitRidge(x, y, penalty, standardize: true).Predict);

            return ScoringRule.LogLoss(p, defaulted);
        }

        double[] penalties = [0.001, 0.1, 10, 1e5];
        Assert.Equal(10, penalties.MinBy(LogLoss));
        Assert.Equal(Math.Log(2), LogLoss(1e5), 0.05);
    }
}

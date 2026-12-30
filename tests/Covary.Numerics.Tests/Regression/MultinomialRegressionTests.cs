using System.Globalization;
using System.Numerics;
using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression;
using static Covary.Numerics.Tests.Distributions.Shared.SamplingAssertions;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression;

public class MultinomialRegressionTests
{
    // the last step moves a line by less than 1e-5, and leaves about the square of that
    private const double Tolerance = 1e-8;

    private static readonly string[] Abc = ["a", "b", "c"];

    // ----- answers worked out by hand ------

    [Fact]
    public void Fit_WhenGivenTwoGroups_FindsTheirSharesAndTheOddsRatios()
    {
        // the model has a free value for each group and outcome, so it gives the shares: 20, 10 and 30 of 60 in the
        // country, and 10, 15 and 30 of 55 in town. The odds of cycling against walking are 10 / 20 and 15 / 10, which
        // is 3 times as much, and those of driving are 30 / 20 and 30 / 10, twice as much
        var fit = WaysToWork();

        AssertClose([20 / 60.0, 10 / 60.0, 30 / 60.0], fit.Predict(0), Tolerance);
        AssertClose([10 / 55.0, 15 / 55.0, 30 / 55.0], fit.Predict(1), Tolerance);
        Assert.Equal(Math.Log(10 / 20.0), fit.Intercept("cycle"), Tolerance);
        Assert.Equal(Math.Log(30 / 20.0), fit.Intercept("drive"), Tolerance);
        Assert.Equal(Math.Log(3), fit.Slopes("cycle")[0], Tolerance);
        Assert.Equal(Math.Log(2), fit.Slopes("drive")[0], Tolerance);
        Assert.Equal(["walk", "cycle", "drive"], fit.Outcomes);

        // the log of an odds ratio has variance 1 / a + 1 / b + 1 / c + 1 / d, for its four counts (Woolf)
        Assert.Equal(Math.Sqrt(1 / 20.0 + 1 / 10.0 + 1 / 10.0 + 1 / 15.0), fit.StandardErrorOfSlope("cycle", 0), 1e-8);
        Assert.Equal(Math.Sqrt(1 / 20.0 + 1 / 30.0 + 1 / 10.0 + 1 / 30.0), fit.StandardErrorOfSlope("drive", 0), 1e-8);
    }

    [Fact]
    public void TestSlopes_WhenGivenTwoGroups_IsTheGTestOfTheirTable()
    {
        // twice the sum of count * log(count / expected), where expected = row total * column total / 115
        double[] counts = [20, 10, 30, 10, 15, 30];
        double[] expected = [.. new double[] { 30, 25, 60 }.Select(n => n * 60 / 115), 30 * 55 / 115.0, 25 * 55 / 115.0,
            60 * 55 / 115.0];
        var g = 2 * counts.Zip(expected, (count, mean) => count * Math.Log(count / mean)).Sum();

        var test = WaysToWork().TestSlopes(..);

        // with 2 degrees of freedom, as many as slopes, the chance to be above g is e^(-g / 2)
        Assert.Equal(g, test.Statistic, Tolerance);
        Assert.Equal(2, test.NullDistribution.DegreesOfFreedom);
        Assert.Equal(Math.Exp(-g / 2), test.PValue, Tolerance);
    }

    [Fact]
    public void Fit_WhenThereAreNoInputs_GivesTheSharesOfTheOutcomes()
    {
        var fit = MultinomialRegression.Fit(new Matrix<double>(4, 0), ["b", "a", "b", "c"], Abc);

        AssertClose([0.25, 0.5, 0.25], fit.Predict([]), Tolerance);
        Assert.Equal(Math.Log(0.25 * 0.5 * 0.25 * 0.5), fit.LogLikelihood, 1e-12);
    }

    // ----- answers with many digits ------

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(3600, 1.7e9, 1e-6)] // hours in a timestamp of seconds, and a millionth
    [InlineData(1e-6, 0, 1e6)]
    [InlineData(1, 1e6, 1)]
    public void Results_WhenThereAreSeveralInputs_AgreeWithManyDigits(double unitA, double startA, double unitB)
    {
        // Newton's method with 50 digits, in mpmath, for the plain a and b
        int[] a = [2, 3, 5, 1, 7, 4, 3, 6, 2, 8, 4, 6, 1, 7];
        int[] b = [7, 1, 4, 3, 2, 8, 5, 6, 2, 3, 5, 1, 6, 7];
        string[] y = [.. "abacbcabcabcac".Select(letter => $"{letter}")];
        var x = Matrix<double>.Create(a.Length, 2, (i, j) => j == 0 ? startA + unitA * a[i] : unitB * b[i]);

        var fit = MultinomialRegression.Fit(x, y, Abc);

        double[] slopes = [0.22808363612335498, -0.29671801359232877, 0.036717919239411877, -0.16437098628229416];
        double[] errors = [0.32277527043606832, 0.32620924658310553, 0.29462532783920631, 0.29285933980945084];
        double[] units = [unitA, unitB, unitA, unitB];
        for (var i = 0; i < 4; i++)
        {
            var (outcome, input) = (Abc[1 + i / 2], i % 2);
            Assert.Equal(slopes[i], fit.Slopes(outcome)[input] * units[i], Tolerance);
            Assert.Equal(errors[i], fit.StandardErrorOfSlope(outcome, input) * units[i], Tolerance);
        }

        // the lines at the start of a, where the intercepts of the plain a are
        var atStart = fit.Predict([startA, 0]);
        Assert.Equal(0.039072093139914378, Math.Log(atStart[1] / atStart[0]), Tolerance);
        Assert.Equal(0.61388051432657707, Math.Log(atStart[2] / atStart[0]), Tolerance);
        Assert.Equal(-14.497026978855361, fit.LogLikelihood, 1e-12);

        // z = slope / error is 0.70663, and the two-sided p-value 0.47980 is that of a standard normal
        var test = fit.TestSlope("b", 0);
        Assert.Equal(slopes[0] / errors[0], test.Statistic, Tolerance);
        Assert.Equal(2 * Normal.Standard.ProbabilityAbove(test.Statistic), test.PValue, 1e-15);

        // 1.959964 is the 97.5% quantile of a standard normal
        var interval = fit.ConfidenceIntervalForSlope("b", 0, 0.95);
        Assert.Equal(slopes[0] - 1.959963984540054 * errors[0], interval.Lower * unitA, 1e-7);
        Assert.Equal(slopes[0] + 1.959963984540054 * errors[0], interval.Upper * unitA, 1e-7);
    }

    [Fact]
    public void Results_WhenTwoInputsAreAlmostEqual_KeepTheirDigits()
    {
        // the a and b of the test above, now as a and a + b / 1e6. That is the same model, where the second slope is
        // 1e6 times that of b. Squaring these inputs would leave 4 digits of its standard error
        int[] a = [2, 3, 5, 1, 7, 4, 3, 6, 2, 8, 4, 6, 1, 7];
        int[] b = [7, 1, 4, 3, 2, 8, 5, 6, 2, 3, 5, 1, 6, 7];
        string[] y = [.. "abacbcabcabcac".Select(letter => $"{letter}")];
        var x = Matrix<double>.Create(a.Length, 2, (i, j) => j == 0 ? a[i] : a[i] + 1e-6 * b[i]);

        var fit = MultinomialRegression.Fit(x, y, Abc);

        Assert.Equal(-0.29671801359232877, 1e-6 * fit.Slopes("b")[1], Tolerance);
        Assert.Equal(-0.16437098628229416, 1e-6 * fit.Slopes("c")[1], Tolerance);
        Assert.Equal(0.32620924658310553, 1e-6 * fit.StandardErrorOfSlope("b", 1), Tolerance);
        Assert.Equal(0.29285933980945084, 1e-6 * fit.StandardErrorOfSlope("c", 1), Tolerance);
    }

    [Fact]
    public void Fit_WhenOnePointIsAsGoodAsImpossible_StillFindsTheSlopes()
    {
        // the last point is an a at 1000, where the others make a chance of about e^-12,400 for it. That rounds to 0
        double[] x = [0, 0, 0, 1, 1, 1, 1000];
        string[] y = ["a", "b", "c", "a", "b", "c", "a"];
        int[] repeats = [1_000_000, 1_000, 2_000, 1_000, 1_000_000, 500_000, 1];

        var fit = MultinomialRegression.Fit(x, y, Abc, repeats);

        // from mpmath, with 60 digits
        Assert.Equal(12.427716322219399, fit.Slopes("b")[0], Tolerance);
        Assert.Equal(11.735069516951355, fit.Slopes("c")[0], Tolerance);
        Assert.Equal(0.031658365814781585, fit.StandardErrorOfSlope("b", 0), Tolerance);
        Assert.Equal(0, fit.Predict(1000)[0]);
    }

    // ----- the same model in other words ------

    [Fact]
    public void Results_WhenThereAreTwoOutcomes_AreThoseOfLogisticRegression()
    {
        var random = new Random(1);
        var fitted = 0;
        for (var sample = 0; sample < 200; sample++)
        {
            var x = HardInputs.Draw(sample % 5, random);
            bool[] isYes = [.. Enumerable.Range(0, x.Rows).Select(_ => random.Next(3) == 0)];
            int[] repeats = [.. Enumerable.Range(0, x.Rows).Select(_ => sample % 2 == 0 ? 1 : random.Next(1, 100))];
            string[] y = [.. isYes.Select(yes => yes ? "yes" : "no")];
            if (isYes.Distinct().Count() == 1) continue;

            LogisticRegression logistic;
            try
            {
                logistic = LogisticRegression.Fit(x, isYes, repeats);
            }
            catch (CalculationException refusal)
            {
                // of several inputs that separate together, each may name another
                Assert.Contains("separates true from false", refusal.Message);
                var error = Assert.Throws<CalculationException>(
                    () => MultinomialRegression.Fit(x, y, ["no", "yes"], repeats));
                Assert.Contains("from another outcome", error.Message);
                continue;
            }

            // in units of the standard errors, as two inputs that are almost equal leave few digits of a slope
            var fit = MultinomialRegression.Fit(x, y, ["no", "yes"], repeats);
            for (var j = 0; j < x.Columns; j++)
            {
                var error = logistic.StandardErrorOfSlope(j);
                Assert.Equal(logistic.Slopes[j] / error, fit.Slopes("yes")[j] / error, Tolerance);
                Assert.Equal(1, fit.StandardErrorOfSlope("yes", j) / error, Tolerance);
                Assert.Equal(logistic.TestSlope(j).PValue, fit.TestSlope("yes", j).PValue, Tolerance);
            }

            var (others, ours) = (logistic.TestSlopes(..), fit.TestSlopes(..));
            Assert.Equal(logistic.Predict(x.Row(0)), fit.Predict(x.Row(0))[1], Tolerance);
            Assert.Equal(1, fit.LogLikelihood / logistic.LogLikelihood, 1e-10);
            Assert.Equal(others.Statistic, ours.Statistic, 1e-9 * Math.Abs(logistic.LogLikelihood));
            Assert.Equal(others.NullDistribution.DegreesOfFreedom, ours.NullDistribution.DegreesOfFreedom);
            fitted++;
        }

        Assert.InRange(fitted, 100, 200);
    }

    [Fact]
    public void Results_WhenAnotherOutcomeIsTheReference_ChangeOnlyTheSlopes()
    {
        // log(p_c / p_b) = log(p_c / p_a) - log(p_b / p_a), so each slope against b is a difference of two against a
        var (x, y) = Sample(count: 60, outcomes: 4, inputs: 2, new Random(3));
        var fit = MultinomialRegression.Fit(x, y, ["a", "b", "c", "d"]);
        var other = MultinomialRegression.Fit(x, y, ["b", "d", "a", "c"]);

        foreach (var outcome in new[] { "c", "d" })
        {
            AssertClose((fit.Slopes(outcome) - fit.Slopes("b")).ToArray(), other.Slopes(outcome), Tolerance);
            Assert.Equal(fit.Intercept(outcome) - fit.Intercept("b"), other.Intercept(outcome), Tolerance);
        }

        AssertClose((-fit.Slopes("b")).ToArray(), other.Slopes("a"), Tolerance);
        Assert.Equal(fit.StandardErrorOfSlope("b", 1), other.StandardErrorOfSlope("a", 1), Tolerance);
        Assert.Equal(fit.LogLikelihood, other.LogLikelihood, 1e-10);
        Assert.Equal(fit.TestSlopes(1..).Statistic, other.TestSlopes(1..).Statistic, 1e-9);
        for (var i = 0; i < x.Rows; i++)
        {
            var p = fit.Predict(x.Row(i));
            AssertClose([p[1], p[3], p[0], p[2]], other.Predict(x.Row(i)), Tolerance);
        }
    }

    [Fact]
    public void Predict_WhenOneOutcomeIsAlmostSure_StaysBetweenZeroAndOneAndAddsUpToOne()
    {
        var fit = WaysToWork();

        foreach (var x in new[] { -1e300, -1e4, -100, -30, 0.5, 30, 100, 1e4, 1e300 })
        {
            var p = fit.Predict(x);
            Assert.All(p.ToArray(), value => Assert.InRange(value, 0, 1));
            Assert.Equal(1, p.ToArray().Sum(), 1e-15);
        }

        // the log of the odds is the line, also where the odds are 1 to 1e47
        var far = fit.Predict(100);
        Assert.Equal(fit.Intercept("cycle") + 100 * fit.Slopes("cycle")[0], Math.Log(far[1] / far[0]), 1e-10);
        Assert.Equal(1, fit.Predict(1000)[1], 1e-15);
    }

    // ----- rows that stand for several points ------

    [Fact]
    public void Fit_WhenRowsAreRepeated_AgreesWithTheRowsWrittenOut()
    {
        var random = new Random(5);
        for (var sample = 0; sample < 50; sample++)
        {
            var (x, y) = Sample(count: 40, outcomes: 3, inputs: 1 + sample % 3, random);
            int[] repeats = [.. y.Select((_, i) => i < 12 ? 1 : random.Next(5))];
            int[] rows = [.. repeats.SelectMany((times, i) => Enumerable.Repeat(i, times))];
            var writtenOut = Matrix<double>.Create(rows.Length, x.Columns, (i, j) => x[rows[i], j]);

            // what a row holds that was not seen does not matter
            for (var i = 0; i < y.Length; i++)
            {
                if (repeats[i] == 0) (x[i, 0], y[i]) = (double.NaN, i % 2 == 0 ? null! : "neither");
            }

            var expected = MultinomialRegression.Fit(writtenOut, [.. rows.Select(i => y[i])], Abc);
            var fit = MultinomialRegression.Fit(x, y, Abc, repeats);

            foreach (var outcome in Abc[1..])
            {
                AssertClose(expected.Slopes(outcome).ToArray(), fit.Slopes(outcome), Tolerance);
                Assert.Equal(expected.Intercept(outcome), fit.Intercept(outcome), Tolerance);
                Assert.Equal(
                    expected.StandardErrorOfSlope(outcome, 0), fit.StandardErrorOfSlope(outcome, 0), Tolerance);
            }

            Assert.Equal(expected.LogLikelihood, fit.LogLikelihood, Tolerance);
            Assert.Equal(expected.TestSlopes(..).PValue, fit.TestSlopes(..).PValue, Tolerance);
        }
    }

    [Fact]
    public void Fit_WhenPointsNeedSeveralBlocks_CountsEachOfThemOnce()
    {
        // the two groups of WaysToWork with 10 times the people. A block has 16 of these 1,150 points
        double[] x = [.. Enumerable.Repeat(0.0, 600), .. Enumerable.Repeat(1.0, 550)];
        string[] y = [.. x.Select((_, i) => i switch
        {
            < 200 or (>= 600 and < 700) => "walk",
            < 300 or (>= 700 and < 850) => "cycle",
            _ => "drive"
        })];

        var fit = MultinomialRegression.Fit(x, y, ["walk", "cycle", "drive"]);

        Assert.Equal(Math.Log(3), fit.Slopes("cycle")[0], Tolerance);
        Assert.Equal(Math.Log(2), fit.Slopes("drive")[0], Tolerance);

        var error = WaysToWork().StandardErrorOfSlope("cycle", 0);
        Assert.Equal(error / Math.Sqrt(10), fit.StandardErrorOfSlope("cycle", 0), Tolerance);
    }

    // ----- outcomes that the inputs separate ------

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1e-6, 0)]
    [InlineData(1e6, 0)]
    [InlineData(1, 1e6)]
    public void Fit_OfEveryWayToGiveSixPointsThreeOutcomes_RefusesThoseWithoutAnAnswer(double unit, double start)
    {
        // a digit has four of the 540 ways, and a 1 in it says that linear programming (scipy.optimize.linprog) found
        // a move of the lines that never makes a point less likely
        const string Separated =
            "F77CEC3750DDF3B0DE761B0006C3750DDC001B0DD4377EE68BDCD168A00A2F7345EF7A2CEF45005168B3BD1677EEC2BB0D8003BB" +
            "0AEC36000D86E7B0DCFBB0AEC373EEF";
        double[] x = [.. new[] { 1, 2, 2, 3, 4, 5 }.Select(value => start + unit * value)];
        var ways = Enumerable.Range(0, 729)
            .Select(way => new[] { 243, 81, 27, 9, 3, 1 }.Select(power => Abc[way / power % 3]).ToArray())
            .Where(y => y.Distinct().Count() == 3);

        var refused = string.Concat(ways.Select(y => Refuses(Matrix<double>.FromColumns(x), y) ? '1' : '0'));

        var expected = BigInteger.Parse("0" + Separated, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Assert.Equal(expected.ToString("B540", CultureInfo.InvariantCulture)[^540..], refused);
    }

    [Fact]
    public void Fit_WhenSamplesAreHard_ThrowsForThoseThatAreSeparated()
    {
        // from linprog too
        int[] separated =
        [
            4, 7, 10, 12, 14, 16, 25, 33, 34, 38, 51, 52, 68, 72, 90, 93, 98, 100, 102, 108, 113, 117, 120, 125, 130,
            134, 138, 147, 151, 154, 166, 167, 168, 169, 170, 172, 175, 177, 182, 183
        ];
        var random = new Random(1);
        var refused = new List<int>();
        for (var sample = 0; sample < 200; sample++)
        {
            var x = HardInputs.Draw(sample % 5, random);
            string[] y = [.. Enumerable.Range(0, x.Rows).Select(_ => Abc[random.Next(3)])];
            if (y.Distinct().Count() < 3) continue;

            if (Refuses(x, y)) refused.Add(sample);
        }

        Assert.Equal(separated, refused);
    }

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Fit_WhenThePointsOverlapVeryLittle_FindsTheSteepSlopes(double unit)
    {
        // a from -2 to 0, b from 0 to 2 and c from 2 to 4, where each pair overlaps by the gap or stays apart by it
        foreach (var gap in new[] { 1e-6, 1e-3, 0.1 })
        {
            string[] y = ["a", "a", "b", "b", "b", "c", "c"];
            double[] Places(double overlap) =>
                [.. new[] { -2, overlap, 0, 1, 2, 2 - overlap, 4 }.Select(value => unit * value)];

            Assert.True(Refuses(Matrix<double>.FromColumns(Places(-gap)), y));

            // at the most likely lines, the probabilities of each outcome add up to its count, also times x
            var x = Places(gap);
            var fit = MultinomialRegression.Fit(x, y, Abc);
            var p = Matrix<double>.From([.. x.Select(value => fit.Predict(value).ToArray())]);
            for (var k = 0; k < 3; k++)
            {
                Assert.Equal(y.Count(outcome => outcome == Abc[k]), p.Column(k).ToArray().Sum(), Tolerance);
                Assert.Equal(
                    x.Where((_, i) => y[i] == Abc[k]).Sum() / unit,
                    p.Column(k).ToArray().Zip(x, (chance, value) => chance * value / unit).Sum(),
                    Tolerance);
            }
        }
    }

    [Fact]
    public void Fit_WhenAnOutcomeIsSeparated_NamesItWithTheInput()
    {
        // input 1 is above 10 for the train alone. The others overlap everywhere, in units that differ by 1e9
        var x = Matrix<double>.From(
            [[1e-6, 1], [2e-6, 3], [3e-6, 2], [4e-6, 1], [2e-6, 2], [3e-6, 3], [2e-6, 11], [3e-6, 12], [1e-6, 13]]);
        string[] y = ["bus", "car", "bus", "car", "bus", "car", "train", "train", "train"];

        foreach (var outcomes in new[] { new[] { "bus", "car", "train" }, ["train", "car", "bus"] })
        {
            var error = Assert.Throws<CalculationException>(() => MultinomialRegression.Fit(x, y, outcomes));
            Assert.StartsWith("Input 1 separates 'train' from another outcome", error.Message);
        }
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(1_000_000)]
    public void Fit_WhenARowWasSeenAMillionTimes_StillNamesWhatSeparates(int times)
    {
        // a is separated by its place, while b and c overlap. The rounding of the heavy rows is far above the weight
        // that is left in those of a
        double[] x = [0, 1, 5, 6, 7, 5, 6, 7];
        string[] y = ["a", "a", "b", "b", "b", "c", "c", "c"];
        int[] repeats = [1, 1, times, 3, 1, 1, times / 2, 5];

        var error = Assert.Throws<CalculationException>(() => MultinomialRegression.Fit(x, y, Abc, repeats));

        Assert.StartsWith("Input 0 separates 'a' from another outcome", error.Message);
    }

    [Fact]
    public void Fit_WhenTheInputsAreAlmostEqualAndSeparate_StillNamesTheOutcome()
    {
        // c has the only place where the inputs are equal, so what they differ by separates it from a. b is there too
        double[] first = [2, 8, 3, 9, 1, 3, 9];
        double[] second = [2.00007, 8.00001, 3.00008, 9, 1.00005, 3.00009, 9];
        string[] y = ["a", "a", "a", "b", "b", "b", "c"];

        // rounding differs with the order of the points
        for (var turn = 0; turn < y.Length; turn++)
        {
            T[] Turned<T>(T[] values) => [.. values[turn..], .. values[..turn]];
            var x = Matrix<double>.FromColumns(Turned(first), Turned(second));

            var error = Assert.Throws<CalculationException>(() => MultinomialRegression.Fit(x, Turned(y), Abc));
            Assert.Contains("separates 'c' from another outcome", error.Message);
        }
    }

    [Fact]
    public void Fit_WhenAnInputIsMadeFromAnother_SaysWhichOne()
    {
        var x = Matrix<double>.Create(9, 2, (i, j) => j == 0 ? i * i % 7 : 32 + 1.8 * (i * i % 7));

        var error = Assert.Throws<CalculationException>(
            () => MultinomialRegression.Fit(x, [.. "abcabcabc".Select(letter => $"{letter}")], Abc));

        Assert.Contains("a linear combination of the others", error.Message);
    }

    // ----- arguments that cannot be ------

    [Fact]
    public void Fit_WhenOutcomesDoNotFit_NamesTheProblem()
    {
        double[] x = [1, 2, 3, 4, 5, 6];
        string[] y = ["a", "b", "c", "b", "a", "c"];

        AssertThrows("outcomes", "At least two outcomes are required, but there are 1", y, ["a"]);
        AssertThrows("outcomes", "outcomes[1] is missing", y, ["a", " ", "c"]);
        AssertThrows("outcomes", "outcomes has 'a' and 'A'", y, ["a", "b", "c", "A"]);
        AssertThrows("outcomes", "outcomes has 'a' and 'a'", y, ["a", "b", "c", "a"]);
        AssertThrows("outcomes", "'d' is never the outcome in y", y, ["a", "b", "c", "d"]);
        AssertThrows("y", "y[2] is 'c', which is not one of the outcomes: a, b", y, ["a", "b"]);
        AssertThrows("y", "y[1] is 'B', which is not", ["a", "B", "c", "b", "a", "c"], Abc);
        AssertThrows("y", "y[1] is missing, which is not", ["a", null!, "c", "b", "a", "c"], Abc);
        AssertThrows("y", "x has 6 points, but y has 5 values", y[1..], Abc);

        // the numbers of the rows are those of the table, also behind a row that was not seen
        var error = Assert.Throws<ArgumentException>(
            "y", () => MultinomialRegression.Fit(x, ["", "b", "c", "b", "a", "?"], Abc, [0, 1, 1, 1, 1, 1]));
        Assert.StartsWith("y[5] is '?'", error.Message);
        Assert.Throws<ArgumentException>("x", () => MultinomialRegression.Fit([1, 2, 3, 4, double.NaN, 6], y, Abc));
        Assert.Throws<ArgumentException>("repeats", () => MultinomialRegression.Fit(x, y, Abc, []));

        void AssertThrows(string parameter, string message, string[] y, string[] outcomes) => Assert.StartsWith(
            message,
            Assert.Throws<ArgumentException>(parameter, () => MultinomialRegression.Fit(x, y, outcomes)).Message);
    }

    [Fact]
    public void Fit_WhenThereAreJustEnoughPoints_FindsAnAnswer()
    {
        // three outcomes and one input need 4 points. With a at both ends and b and c between them, x does not matter
        var fit = MultinomialRegression.Fit([1, 2, 2, 3], ["a", "b", "c", "a"], Abc);
        AssertClose([0.5, 0.25, 0.25], fit.Predict(7), Tolerance);

        // a row that was seen twice is two points, and here that does not help
        Assert.Throws<ArgumentException>("x", () => MultinomialRegression.Fit([1, 2, 3], Abc, Abc));
        Assert.Throws<CalculationException>(() => MultinomialRegression.Fit([1, 2, 3], Abc, Abc, [1, 2, 1]));
    }

    [Fact]
    public void Questions_WhenTheyDoNotFitTheModel_Throw()
    {
        var fit = WaysToWork();
        Action<string>[] questions =
        [
            outcome => fit.Intercept(outcome),
            outcome => fit.Slopes(outcome),
            outcome => fit.StandardErrorOfSlope(outcome, 0),
            outcome => fit.ConfidenceIntervalForSlope(outcome, 0, 0.95),
            outcome => fit.TestSlope(outcome, 0),
        ];

        foreach (var ask in questions)
        {
            var reference = Assert.Throws<ArgumentException>("outcome", () => ask("walk"));
            var unknown = Assert.Throws<ArgumentException>("outcome", () => ask("fly"));
            Assert.StartsWith("'walk' is the reference", reference.Message);
            Assert.StartsWith("There is no outcome 'fly'. The outcomes are walk, cycle, drive", unknown.Message);
            Assert.Throws<ArgumentNullException>("outcome", () => ask(null!));
        }

        Assert.Throws<ArgumentException>("x", () => fit.Predict([1, 2]));
        Assert.Throws<ArgumentException>("x", () => fit.Predict(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>("input", () => fit.StandardErrorOfSlope("cycle", 1));
        Assert.Throws<ArgumentOutOfRangeException>("input", () => fit.TestSlope("cycle", -1));
        Assert.Throws<ArgumentOutOfRangeException>("inputs", () => fit.TestSlopes(1..));
        Assert.Throws<ArgumentOutOfRangeException>(
            "confidence", () => fit.ConfidenceIntervalForSlope("cycle", 0, 95));
    }

    [Fact]
    public void Results_WhenWhatComesBackIsChanged_StayThoseOfTheFit()
    {
        var (x, y) = Sample(count: 40, outcomes: 3, inputs: 2, new Random(8));
        string[] outcomes = [.. Abc];
        var fit = MultinomialRegression.Fit(x, y, outcomes);
        var (slope, test) = (fit.Slopes("b")[0], fit.TestSlopes(..1));

        fit.Slopes("b")[0] = 100;
        fit.Outcomes[1] = "z";
        outcomes[1] = "z";
        x[0, 0] = 100;

        Assert.Equal(slope, fit.Slopes("b")[0]);
        Assert.Equal(test.PValue, fit.TestSlopes(..1).PValue);
    }

    // ----- many samples ------

    [Fact]
    public void Intervals_WhenRepeatedForManySamples_ContainTheTruthAsOftenAsTheySay()
    {
        // the true slopes are those of Sample, and the last input does not matter
        const int Samples = 300;
        var random = new Random(1);
        var (hits, falseAlarms) = (0, 0);
        for (var sample = 0; sample < Samples; sample++)
        {
            var (x, y) = Sample(count: 100, outcomes: 3, inputs: 2, random);
            var fit = MultinomialRegression.Fit(x, y, Abc);

            var slope = fit.ConfidenceIntervalForSlope("c", 0, 0.9);
            if (slope.Lower <= 1 && 1 <= slope.Upper) hits++;
            if (fit.TestSlopes(1..2).PValue <= 0.1) falseAlarms++;
        }

        AssertShare(0.9, hits, Samples);
        AssertShare(0.1, falseAlarms, Samples);
    }

    [Fact]
    public void CrossValidation_OfThreeOutcomes_GivesTheSharesOfTheOtherPoints()
    {
        // the model has a free value for each group and outcome, so it predicts the shares of the other points in the
        // group. The counts are 3, 2 and 2 at 0, and 2, 2 and 3 at 1. Without a c at 1, 2 of each are left there
        double[] x = [0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1];
        string[] y = ["a", "a", "a", "b", "b", "c", "c", "a", "a", "b", "b", "c", "c", "c"];

        var predicted = CrossValidation.Predict(
            x, y, folds: 14, new Random(1), (x, y) => MultinomialRegression.Fit(x, y, Abc).Predict);

        AssertClose([2 / 6.0, 2 / 6.0, 2 / 6.0], predicted.Row(0), Tolerance);
        AssertClose([3 / 6.0, 1 / 6.0, 2 / 6.0], predicted.Row(3), Tolerance);
        AssertClose([2 / 6.0, 2 / 6.0, 2 / 6.0], predicted.Row(13), Tolerance);

        // a fold with every c says so, instead of a prediction with two numbers
        string[] groups = [.. y.Select(outcome => outcome == "c" ? "last" : "first")];
        var error = Assert.Throws<CalculationException>(() => CrossValidation.Predict(
            Matrix<double>.FromColumns(x), y, groups, 2, new Random(1),
            (x, y) => MultinomialRegression.Fit(x, y, Abc).Predict));
        Assert.Contains("is never the outcome in y", error.Message);
    }

    private static MultinomialRegression WaysToWork() => MultinomialRegression.Fit(
        [0, 0, 0, 1, 1, 1],
        ["walk", "cycle", "drive", "walk", "cycle", "drive"],
        ["walk", "cycle", "drive"],
        [20, 10, 30, 10, 15, 30]);

    /// <summary>
    /// Standard normal inputs. Outcome k, counted from 0, has the line k / 2 * x0. The names are a, b, c and so on.
    /// </summary>
    private static (Matrix<double> X, string[] Y) Sample(int count, int outcomes, int inputs, Random random)
    {
        var x = Matrix<double>.Create(count, inputs, (_, _) => Normal.Standard.Sample(random));
        var y = new string[count];
        for (var i = 0; i < count; i++)
        {
            double[] odds = [.. Enumerable.Range(0, outcomes).Select(k => Math.Exp(k / 2.0 * x[i, 0]))];
            var place = random.NextDouble() * odds.Sum();
            var k = 0;
            while (k < outcomes - 1 && place >= odds[k]) place -= odds[k++];
            y[i] = $"{(char)('a' + k)}";
        }

        return (x, y);
    }

    private static bool Refuses(Matrix<double> x, string[] y)
    {
        try
        {
            MultinomialRegression.Fit(x, y, ["a", "b", "c"]);
            return false;
        }
        catch (CalculationException error)
        {
            Assert.Contains("from another outcome", error.Message);
            return true;
        }
    }
}

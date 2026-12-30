using System.Text.RegularExpressions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression;

/// <summary>Fits to a table that was already counted. Every answer has to be that of the rows written out.</summary>
public class RepeatsTests
{
    private delegate LinearRegression LineFit(ReadOnlySpan<double> x, ReadOnlySpan<double> y);

    // ----- worked examples ------

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(1_000_000)]
    [InlineData(700_000_000)]
    public void LinearFit_WhenEveryRowIsRepeated_OnlyTheNoiseIsBetterKnown(int times)
    {
        // the closest line to (0, 1), (1, 2) and (2, 6) is 0.5 + 2.5 * x, and the squares of its misses add up to 1.5
        // so written out they add up to 1.5 * times, with 3 * times - 2 degrees of freedom
        var fit = LinearRegression.Fit([0, 1, 2], [1, 2, 6], repeats: [times, times, times]);

        Assert.Equal(0.5, fit.Intercept, 1e-14);
        AssertClose([2.5], fit.Slopes, 1e-14);
        AssertClose([0.5, -1, 0.5], fit.Residuals, 1e-14);
        Assert.Equal(3 * times - 2, fit.DegreesOfFreedom);
        Assert.Equal(1 - 1.5 / 14, fit.RSquared, 1e-14);

        // the squares of x from its mean add up to 2 * times
        var variance = 1.5 * times / (3.0 * times - 2);
        Assert.Equal(1, fit.ResidualStandardDeviation / Math.Sqrt(variance), 1e-14);
        Assert.Equal(1, fit.StandardErrorOfSlope(0) / Math.Sqrt(variance / 2 / times), 1e-14);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    [InlineData(10_000_000)]
    public void LogisticFit_WhenGivenTheFourCountsOfATrial_FindsTheOddsRatio(int times)
    {
        // 14 of 40 recover without a drug and 25 of 40 with it. The log of an odds ratio has variance
        // 1 / a + 1 / b + 1 / c + 1 / d, for the four counts
        var fit = LogisticRegression.Fit(
            [0, 0, 1, 1], [true, false, true, false], [14 * times, 26 * times, 25 * times, 15 * times]);

        Assert.Equal(Math.Log(14.0 / 26), fit.Intercept, 1e-8);
        Assert.Equal(Math.Log(65.0 / 21), fit.Slopes[0], 1e-8);
        var variance = (1.0 / 14 + 1.0 / 26 + 1.0 / 25 + 1.0 / 15) / times;
        Assert.Equal(1, fit.StandardErrorOfSlope(0) / Math.Sqrt(variance), 1e-8);

        var each = 14 * Math.Log(0.35) + 26 * Math.Log(0.65) + 25 * Math.Log(0.625) + 15 * Math.Log(0.375);
        Assert.Equal(1, fit.LogLikelihood / (times * each), 1e-13);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    [InlineData(10_000_000)]
    public void PoissonFit_WhenGivenTwoGroups_FindsTheirRates(int times)
    {
        // the first group has 2 * 3 + 1 * 6 = 12 counts in an exposure of 2 * 1 + 1 * 4 = 6, so a rate of 2. The other
        // has 3 * 5 = 15 in 3 * 1, so 5. The log of a rate has variance 1 / count
        var fit = PoissonRegression.Fit(
            [0, 0, 1], [3, 6, 5], exposures: [1, 4, 1], repeats: [2 * times, times, 3 * times]);

        Assert.Equal(2, fit.Predict(0), 1e-8);
        Assert.Equal(5, fit.Predict(1), 1e-8);
        Assert.Equal(1, fit.StandardErrorOfSlope(0) / Math.Sqrt((1.0 / 12 + 1.0 / 15) / times), 1e-8);

        // the means are 2, 8 and 5, and there are 6 * times points
        var squares = times * (2 * (3 - 2) * (3 - 2) / 2.0 + (6 - 8) * (6 - 8) / 8.0);
        Assert.Equal(1, fit.Dispersion * (6.0 * times - 2) / squares, 1e-7);
    }

    // ----- against the rows written out ------

    [Fact]
    public void LinearFit_ForRandomTables_AgreesWithTheRowsWrittenOut() =>
        AssertEachTable((table, rows, hasSecond) =>
        {
            var errors = hasSecond ? table.Second : null;
            double[] y = [.. rows.Select(i => table.Y[i])];
            double[] writtenErrors = [.. rows.Select(i => table.Second[i])];

            return (
                () => Members(LinearRegression.Fit(table.X, table.Y, errors, table.Repeats), rows),
                () => Members(
                    hasSecond
                        ? LinearRegression.Fit(table.RowsOf(rows), y, writtenErrors)
                        : LinearRegression.Fit(table.RowsOf(rows), y),
                    [.. Enumerable.Range(0, rows.Length)]));
        });

    [Fact]
    public void LogisticFit_ForRandomTables_AgreesWithTheRowsWrittenOut() =>
        AssertEachTable((table, rows, _) => (
            () => Members(LogisticRegression.Fit(table.X, table.Answers, table.Repeats)),
            () => Members(LogisticRegression.Fit(table.RowsOf(rows), [.. rows.Select(i => table.Answers[i])]))));

    [Fact]
    public void PoissonFit_ForRandomTables_AgreesWithTheRowsWrittenOut() =>
        AssertEachTable((table, rows, hasSecond) =>
        {
            int[] counts = [.. rows.Select(i => table.Counts[i])];
            double[] exposures = [.. rows.Select(i => table.Second[i])];

            return (
                () => Members(PoissonRegression.Fit(
                    table.X, table.Counts, hasSecond ? table.Second : null, table.Repeats)),
                () => Members(hasSecond
                    ? PoissonRegression.Fit(table.RowsOf(rows), counts, exposures)
                    : PoissonRegression.Fit(table.RowsOf(rows), counts)));
        });

    /// <summary>
    /// Asks both fits of 300 random tables the same questions. Where one refuses, the other has to say the same.
    /// </summary>
    private static void AssertEachTable(
        Func<Table, int[], bool, (Func<Dictionary<string, double>> Counted, Func<Dictionary<string, double>> Written)>
            questions)
    {
        var random = new Random(1);
        var (answered, refused) = (0, 0);
        for (var trial = 0; trial < 300; trial++)
        {
            var table = Table.Draw(random);
            int[] rows = [.. table.Repeats.Index().SelectMany(row => Enumerable.Repeat(row.Index, row.Item))];
            var (counted, written) = questions(table, rows, trial % 2 == 0);

            var expected = Ask(written, out var error);
            var actual = Ask(counted, out var sameError);
            Assert.Equal(error, sameError);
            if (expected is null || actual is null)
            {
                refused++;
                continue;
            }

            answered++;
            Assert.Equal(expected.Keys, actual.Keys);
            foreach (var (member, value) in expected)
            {
                Assert.True(
                    Math.Abs(actual[member] - value) <= 1e-8 * (1 + Math.Abs(value)),
                    $"Table {trial}: {member} is {actual[member]}, but {value} for the rows written out");
            }
        }

        // both kinds have to be there, or the test says little
        Assert.InRange(answered, 100, 300);
        Assert.InRange(refused, 1, 200);

        static Dictionary<string, double>? Ask(Func<Dictionary<string, double>> question, out string? error)
        {
            error = null;
            try
            {
                return question();
            }
            catch (Exception refusal) when (refusal is ArgumentException or CalculationException)
            {
                // of inputs that only together separate or depend on each other, either can be the one that is named
                error = Regex.Replace(refusal.Message, @"^Input \d", "Input");
                return null;
            }
        }
    }

    private static Dictionary<string, double> Members(LinearRegression fit, int[] rows)
    {
        var inputs = fit.Slopes.Length;
        double[] at = [.. Enumerable.Range(1, inputs)];
        var covariance = fit.CoefficientCovariance();
        var members = new Dictionary<string, double>
        {
            ["Intercept"] = fit.Intercept,
            ["DegreesOfFreedom"] = fit.DegreesOfFreedom,
            ["ResidualStandardDeviation"] = fit.ResidualStandardDeviation,
            ["RSquared"] = fit.RSquared,
            ["Predict"] = fit.Predict(at),
            ["StandardErrorAt"] = fit.StandardErrorAt(at),
            ["ConfidenceIntervalAt"] = fit.ConfidenceIntervalAt(at, 0.9).Upper,
            ["TestSlopes, all"] = fit.TestSlopes(..).PValue,
            ["TestSlopes, first"] = fit.TestSlopes(0..1).PValue,
        };
        for (var j = 0; j < inputs; j++)
        {
            members[$"Slopes[{j}]"] = fit.Slopes[j];
            members[$"StandardErrorOfSlope {j}"] = fit.StandardErrorOfSlope(j);
            members[$"ConfidenceIntervalForSlope {j}"] = fit.ConfidenceIntervalForSlope(j, 0.9).Lower;
            members[$"TestSlope {j}"] = fit.TestSlope(j).PValue;
            for (var i = 0; i <= inputs; i++) members[$"Covariance {i}, {j + 1}"] = covariance[i, j + 1];
        }

        for (var k = 0; k < rows.Length; k++) members[$"Residuals, point {k}"] = fit.Residuals[rows[k]];
        try
        {
            members["PredictionIntervalAt"] = fit.PredictionIntervalAt(at, 0.9).Upper;
        }
        catch (InvalidOperationException)
        {
            members["PredictionIntervalAt refuses"] = 1;
        }

        return members;
    }

    private static Dictionary<string, double> Members(LogisticRegression fit)
    {
        double[] at = [.. Enumerable.Range(1, fit.Slopes.Length)];
        var members = new Dictionary<string, double>
        {
            ["Intercept"] = fit.Intercept,
            ["LogLikelihood"] = fit.LogLikelihood,
            ["Predict"] = fit.Predict(at),
            ["ConfidenceIntervalAt"] = fit.ConfidenceIntervalAt(at, 0.9).Upper,
            ["TestSlopes, all"] = fit.TestSlopes(..).PValue,
            ["TestSlopes, first"] = fit.TestSlopes(0..1).Statistic,
        };
        for (var j = 0; j < fit.Slopes.Length; j++)
        {
            members[$"Slopes[{j}]"] = fit.Slopes[j];
            members[$"StandardErrorOfSlope {j}"] = fit.StandardErrorOfSlope(j);
            members[$"ConfidenceIntervalForSlope {j}"] = fit.ConfidenceIntervalForSlope(j, 0.9).Lower;
            members[$"TestSlope {j}"] = fit.TestSlope(j).PValue;
        }

        return members;
    }

    private static Dictionary<string, double> Members(PoissonRegression fit)
    {
        double[] at = [.. Enumerable.Range(1, fit.Slopes.Length)];
        var members = new Dictionary<string, double> { ["Intercept"] = fit.Intercept, ["Predict"] = fit.Predict(at) };
        foreach (var asked in new[] { fit, fit.AsQuasiPoisson() })
        {
            var name = asked.IsQuasiPoisson ? "quasi-Poisson" : "Poisson";
            members[$"{name} Dispersion"] = asked.Dispersion;
            members[$"{name} ConfidenceIntervalAt"] = asked.ConfidenceIntervalAt(at, 0.9).Upper;
            members[$"{name} TestSlopes, all"] = asked.TestSlopes(..).PValue;
            members[$"{name} TestSlopes, first"] = asked.TestSlopes(0..1).Statistic;
            for (var j = 0; j < fit.Slopes.Length; j++)
            {
                members[$"{name} Slopes[{j}]"] = asked.Slopes[j];
                members[$"{name} StandardErrorOfSlope {j}"] = asked.StandardErrorOfSlope(j);
                members[$"{name} ConfidenceIntervalForSlope {j}"] = asked.ConfidenceIntervalForSlope(j, 0.9).Lower;
                members[$"{name} TestSlope {j}"] = asked.TestSlope(j).PValue;
            }
        }

        return members;
    }

    /// <summary>A table with 1 to 3 inputs. Second holds the standard errors, or the exposures.</summary>
    private sealed record Table(
        Matrix<double> X, double[] Y, bool[] Answers, int[] Counts, double[] Second, int[] Repeats)
    {
        public static Table Draw(Random random)
        {
            // few places, so that some tables are dependent or separated, and large repeats among small ones
            var x = Matrix<double>.Create(random.Next(3, 14), random.Next(1, 4), (_, _) => random.Next(-2, 3));
            double[] Each(Func<int, double> value) => [.. Enumerable.Range(0, x.Rows).Select(value)];

            return new Table(
                x,
                Each(i => x[i, 0] + 4 * random.NextDouble()),
                [.. Enumerable.Range(0, x.Rows).Select(_ => random.Next(2) == 0)],
                [.. Enumerable.Range(0, x.Rows).Select(_ => random.Next(6))],
                random.Next(4) == 0 ? Each(_ => 0.5) : Each(_ => 0.2 + random.NextDouble()),
                [.. Enumerable.Range(0, x.Rows).Select(_ => random.Next(10) == 0 ? 300 : random.Next(4))]);
        }

        public Matrix<double> RowsOf(int[] rows) =>
            Matrix<double>.Create(rows.Length, X.Columns, (k, j) => X[rows[k], j]);
    }

    // ----- rows that were not seen ------

    [Fact]
    public void Fit_WhenARowWasNotSeen_IgnoresWhateverItHolds()
    {
        // the mean of a group without anybody in it is NaN. Without that row, x is 0, 1, 2 and has a second input that
        // does not vary, so it is that row too that the check for dependent inputs has to leave out
        double[] x = [0, double.NaN, 1, 2, 5];
        int[] repeats = [1, 0, 1, 1, 0];

        var line = LinearRegression.Fit(x, [1, double.NaN, 2, 6, 4], [1, -1, 1, 1, 1], repeats);
        AssertClose([2.5], line.Slopes, 1e-14);
        Assert.Equal(1, line.DegreesOfFreedom);

        // Residuals keeps the rows of the table. The line is at 13 where x is 5
        Assert.Equal(double.NaN, line.Residuals[1]);
        AssertClose([0.5, -1, 0.5, -9], [line.Residuals[0], .. line.Residuals[2..].ToArray()], 1e-14);

        var curve = LogisticRegression.Fit(x, [true, true, false, true, true], repeats);
        Assert.Equal(LogisticRegression.Fit([0, 1, 2], [true, false, true]).Slopes[0], curve.Slopes[0], 1e-12);

        var counts = PoissonRegression.Fit(x, [1, -5, 2, 4, 9], [1, 0, 1, 1, 1], repeats);
        Assert.Equal(PoissonRegression.Fit([0, 1, 2], [1, 2, 4]).Slopes[0], counts.Slopes[0], 1e-12);

        var dependent = Matrix<double>.From([[0, 1], [1, 1], [2, 1], [3, 1], [4, 7]]);
        var error = Assert.Throws<CalculationException>(
            () => LinearRegression.Fit(dependent, [1, 2, 6, 3, 1], repeats: [1, 1, 1, 1, 0]));
        Assert.StartsWith("Input 1 is the same at every point", error.Message);
    }

    [Fact]
    public void Fit_WhenAnotherValueIsWrong_NamesItsRowInTheTable()
    {
        double[] x = [0, 1, 2, double.NaN, 4, 5];
        int[] repeats = [0, 0, 1, 1, 2, 2];

        var y = new double[6];

        var error = Assert.Throws<ArgumentException>("x", () => LinearRegression.Fit(x, y, repeats: repeats));
        Assert.StartsWith("x[3] is NaN", error.Message);

        error = Assert.Throws<ArgumentException>(
            "standardErrors", () => LinearRegression.Fit([0, 1, 2, 3, 4, 5], y, [0, 1, 1, 0, 1, 1], repeats));
        Assert.StartsWith("standardErrors[3] is 0", error.Message);
    }

    // ----- where many repeats could hide a check ------

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(1_000_000)]
    [InlineData(700_000_000)]
    public void TestSlope_WhenThePointsAreAlmostOnALine_ComparesTheNoiseWithOnePoint(int times)
    {
        // (2, 3 + d) is above the line through (0, 1) and (1, 2). The misses are d / 6, -d / 3 and d / 6, so their
        // squares add up to d^2 / 6 for each time. This d is 1.1e-13, and rounding is about 1e-15 of y
        var d = Math.Pow(2, -43);
        var fit = LinearRegression.Fit([0, 1, 2], [1, 2, 3 + d], repeats: [times, times, times]);

        // the squares of x from its mean add up to 2 * times
        var standardError = Math.Sqrt(d * d / 6 / (3.0 * times - 2) / 2);
        Assert.Equal(1, fit.TestSlope(0).Statistic * standardError, 0.02);

        var exact = LinearRegression.Fit([0, 1, 2], [1, 2, 3], repeats: [times, times, times]);
        Assert.Throws<CalculationException>(() => exact.TestSlope(0));
    }

    [Theory]
    [InlineData(1, 1e-6)]
    [InlineData(1, 1)]
    [InlineData(1, 1e6)]
    [InlineData(1_000_000, 1)]
    [InlineData(2_000_000_000, 1)]
    public void RSquared_WhenYDoesNotVaryAmongThePoints_IsNaN(int times, double unit)
    {
        // y differs in one point by d = 4e-15 of it, and the variance of the points is d^2 / 4 for (0, 0, 0, d). Beside
        // a million points like the first, it is d^2 / a million, and then y varies by less than rounding
        var y = unit * (1 + Math.Pow(2, -48));
        var fit = LinearRegression.Fit([0, 1, 2, 3], [unit, unit, unit, y], repeats: [times, 1, 1, 1]);

        Assert.Equal(times > 1, double.IsNaN(fit.RSquared));

        fit = LinearRegression.Fit([0, 1, 2, 3], [unit, unit, unit, unit], repeats: [times, 1, 1, 1]);
        Assert.Equal(double.NaN, fit.RSquared);
    }

    // ----- repeats that cannot be ------

    [Theory]
    [InlineData(new int[0], "y has 3 values, but repeats has 0")]
    [InlineData(new[] { 1, 2 }, "y has 3 values, but repeats has 2")]
    [InlineData(new[] { 1, 2, 3, 4 }, "y has 3 values, but repeats has 4")]
    [InlineData(new[] { 1, -1, 3 }, "repeats[1] is -1")]
    [InlineData(new[] { 0, 0, 0 }, "repeats is 0 for every row")]
    [InlineData(new[] { int.MaxValue, 0, 1 }, "repeats add up to 2147483648")]
    public void Fit_WhenRepeatsCannotBe_SaysWhy(int[] repeats, string message)
    {
        Action[] fits =
        [
            () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], repeats: repeats),
            () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], [1, 1, 2], repeats),
            () => LogisticRegression.Fit([0, 1, 2], [true, false, true], repeats),
            () => PoissonRegression.Fit([0, 1, 2], [1, 2, 6], repeats: repeats),
            () => PoissonRegression.Fit([0, 1, 2], [1, 2, 6], [1, 1, 2], repeats),
        ];

        foreach (var fit in fits) Assert.StartsWith(message, Assert.Throws<ArgumentException>("repeats", fit).Message);
    }

    [Fact]
    public void Fit_WhenThereAreJustEnoughPoints_CountsThePointsAndNotTheRows()
    {
        // two rows make one point too few, and a third point at one of them is enough
        Assert.Throws<ArgumentException>("x", () => LinearRegression.Fit([0, 1], [1, 2], repeats: [1, 1]));
        Assert.Equal(1, LinearRegression.Fit([0, 1], [1, 2], repeats: [1, 2]).DegreesOfFreedom);

        // without inputs the line is flat, and one row is enough
        var flat = LinearRegression.Fit(new Matrix<double>(1, 0), [7], repeats: [3]);
        Assert.Equal(7, flat.Intercept);
        Assert.Equal(double.NaN, flat.RSquared);

        var most = LinearRegression.Fit([0, 1], [1, 2], repeats: [1, int.MaxValue - 1]);
        Assert.Equal(int.MaxValue - 2, most.DegreesOfFreedom);
    }

    // ----- how a call is written ------

    [Fact]
    public void Fit_WithAThirdList_StillTakesItForTheErrorsOrTheExposures()
    {
        // with errors of 1, 2 and 1 there is 1 degree of freedom, and with repeats there would be 2
        double[] x = [0, 1, 2], y = [1, 2, 6], errors = [1, 2, 1];
        var table = Matrix<double>.FromColumns(x);
        var vector = Vector<double>.From(errors);
        LinearRegression[] lines =
        [
            LinearRegression.Fit(x, y, [1, 2, 1]),
            LinearRegression.Fit(x, y, errors),
            LinearRegression.Fit(x, y, vector),
            LinearRegression.Fit(x, y, standardErrors: errors),
            LinearRegression.Fit(x, y, standardErrors: [1, 2, 1]),
            LinearRegression.Fit(table, y, [1, 2, 1]),
            LinearRegression.Fit(table, y, errors),
            LinearRegression.Fit(table, y, errors.AsSpan()),
        ];
        var expected = lines[0].StandardErrorOfSlope(0);
        foreach (var line in lines)
        {
            Assert.Equal(1, line.DegreesOfFreedom);
            Assert.Equal(expected, line.StandardErrorOfSlope(0));
        }

        // the same counts in twice and four times the exposure have a smaller slope
        var rate = PoissonRegression.Fit([0, 1, 2], [1, 2, 4], [1, 2, 4]);
        Assert.Equal(0, rate.Slopes[0], 1e-9);
        Assert.Equal(rate.Slopes[0], PoissonRegression.Fit(table, [1, 2, 4], exposures: [1, 2, 4]).Slopes[0]);
    }

    [Fact]
    public void Fit_WithAnEmptyOrMissingThirdList_DoesNotIgnoreIt()
    {
        double[] none = [];
        double[] missing = null!;

        Assert.Throws<ArgumentException>("standardErrors", () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], []));
        Assert.Throws<ArgumentException>("standardErrors", () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], none));
        Assert.Throws<ArgumentException>("standardErrors", () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], missing));
        Assert.Throws<ArgumentException>(
            "standardErrors", () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], [], [1, 2, 1]));
        Assert.Throws<ArgumentException>("exposures", () => PoissonRegression.Fit([0, 1, 2], [1, 2, 6], []));
        Assert.Throws<ArgumentException>(
            "exposures", () => PoissonRegression.Fit([0, 1, 2], [1, 2, 6], none, [1, 2, 1]));
        Assert.Throws<ArgumentException>("repeats", () => LinearRegression.Fit([0, 1, 2], [1, 2, 6], repeats: []));
        Assert.Throws<ArgumentException>("repeats", () => LogisticRegression.Fit([0, 1, 2], [true, false, true], []));
    }

    [Fact]
    public void Fit_AsADelegate_IsStillTheOneWithoutRepeats()
    {
        double[] x = [0, 1, 2], y = [1, 2, 6];
        bool[] answers = [true, false, true];
        var table = Matrix<double>.FromColumns(x);

        LineFit line = LinearRegression.Fit;
        Func<Matrix<double>, ReadOnlySpan<double>, ReadOnlySpan<double>, LinearRegression> withErrors =
            LinearRegression.Fit;
        Func<Matrix<double>, ReadOnlySpan<bool>, LogisticRegression> curve = LogisticRegression.Fit;
        Func<Matrix<double>, ReadOnlySpan<int>, PoissonRegression> counts = PoissonRegression.Fit;

        Assert.Equal(1, line(x, y).DegreesOfFreedom);
        Assert.Equal(1, withErrors(table, y, [1, 2, 1]).DegreesOfFreedom);
        Assert.Equal(LogisticRegression.Fit(x, answers).Slopes[0], curve(table, answers).Slopes[0]);
        Assert.Equal(PoissonRegression.Fit(x, [1, 2, 6]).Slopes[0], counts(table, [1, 2, 6]).Slopes[0]);
    }

    [Fact]
    public void CrossValidation_OfACountedTable_TakesPairs()
    {
        // each y is an answer and how often it was given, so a fold keeps them together
        double[] doses = [0, 0, 1, 1, 2, 2, 3, 3];
        (bool Worked, int Times)[] answers =
            [(true, 1), (false, 9), (true, 3), (false, 7), (true, 6), (false, 4), (true, 9), (false, 1)];

        var predicted = CrossValidation.Predict<(bool Worked, int Times)>(doses, answers, 8, new Random(1), (x, y) =>
            LogisticRegression.Fit(x, [.. y.Select(row => row.Worked)], [.. y.Select(row => row.Times)]).Predict);

        for (var i = 2; i < 8; i++) Assert.True(predicted[i] > predicted[i % 2]);
    }
}

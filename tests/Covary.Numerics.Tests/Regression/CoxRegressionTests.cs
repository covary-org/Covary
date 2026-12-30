using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression;
using Covary.Numerics.Statistics;
using static Covary.Numerics.Statistics.SurvivalTime;
using static Covary.Numerics.Tests.Distributions.Shared.SamplingAssertions;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression;

public class CoxRegressionTests
{
    // the last step moves a line by less than 1e-5, and leaves about the square of that
    private const double Tolerance = 1e-8;

    // ----- answers worked out by hand ------

    [Fact]
    public void Fit_WhenThreeSubjectsAreFollowed_FindsTheHazardRatioByHand()
    {
        // at 1 the event comes to a subject with x = 1, where the risks are h, 1 and h, for h = e^slope. At 2 it comes
        // to the one with x = 0, among 1 and h. The likelihood h / (2h + 1) * 1 / (1 + h) is highest at h^2 = 1/2
        var h = Math.Sqrt(0.5);

        var fit = CoxRegression.Fit([1, 0, 1], [EventAt(1), EventAt(2), CensoredAt(3)]);

        Assert.Equal(Math.Log(h), fit.Slopes[0], Tolerance);
        Assert.Equal(Math.Log(h / (2 * h + 1) / (1 + h)), fit.LogLikelihood, Tolerance);
        Assert.Equal(h, fit.HazardRatio(1, 0), Tolerance);
        Assert.Equal(h * h, fit.HazardRatio([3], [1]), Tolerance);

        // the variance of x among those at risk is p * (1 - p), where p is the share of the risk that has x = 1
        var information = 2 * h / ((2 * h + 1) * (2 * h + 1)) + h / ((1 + h) * (1 + h));
        Assert.Equal(1 / Math.Sqrt(information), fit.StandardErrorOfSlope(0), Tolerance);

        // without the input, each of 3 and then each of 2 is equally likely
        var test = fit.TestSlopes(..);
        Assert.Equal(2 * (Math.Log(h / (2 * h + 1) / (1 + h)) + Math.Log(6)), test.Statistic, Tolerance);
        Assert.Equal(1, test.NullDistribution.DegreesOfFreedom);
    }

    [Fact]
    public void Predict_WhenThreeSubjectsWereFollowed_GivesTheCurveByHand()
    {
        // the cumulative hazard for x = 0 grows by 1 / risk at each event: 1 / (2h + 1) at 1, and 1 / (1 + h) at 2
        var h = Math.Sqrt(0.5);
        var (first, second) = (1 / (2 * h + 1), 1 / (2 * h + 1) + 1 / (1 + h)); // 0.414 and 1

        var fit = CoxRegression.Fit([1, 0, 1], [EventAt(1), EventAt(2), CensoredAt(3)]);
        var (plain, other) = (fit.Predict(0), fit.Predict([1]));

        Assert.Equal(1, plain.ProbabilityAbove(0.9));
        Assert.Equal(Math.Exp(-first), plain.ProbabilityAbove(1), Tolerance);
        Assert.Equal(Math.Exp(-first), plain.ProbabilityAbove(1.9), Tolerance);
        Assert.Equal(Math.Exp(-second), plain.ProbabilityAbove(2), Tolerance);
        Assert.Equal(Math.Exp(-second), plain.ProbabilityAbove(3), Tolerance);
        Assert.Equal(Math.Exp(-second * h), other.ProbabilityAbove(3), Tolerance);

        // the curves fall to 0.661 and then 0.368, and to 0.746 and then 0.493
        Assert.Equal((1, 2, 2), (plain.Quantile(0.3), plain.Quantile(0.5), other.Quantile(0.5)));
        Assert.Equal(3, plain.LastTime);
        var error = Assert.Throws<CalculationException>(() => other.Quantile(0.6));
        Assert.StartsWith("The curve only falls to 0.493 by the last time, 3", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>("time", () => plain.ProbabilityAbove(3.1));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => plain.ProbabilityAbove(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>("probability", () => plain.Quantile(1));
    }

    [Fact]
    public void Fit_WhenEventsAreAtTheSameTime_CountsThemByEfronsMethod()
    {
        // two events at 1, to x = 1 and x = 0, while another with x = 1 is at risk. At the second, half of each of the
        // two is left: h / ((2h + 1) * (2h + 1 - (h + 1) / 2)) is highest at h^2 = 1/6. Breslow's method takes
        // 2h + 1 twice, and has h = 1/2
        var h = Math.Sqrt(1 / 6.0);

        var fit = CoxRegression.Fit([1, 0, 1], [EventAt(1), EventAt(1), CensoredAt(1)]);

        Assert.Equal(h, fit.HazardRatio(1, 0), Tolerance);
        Assert.Equal(
            Math.Exp(-1 / (2 * h + 1) - 1 / (1.5 * h + 0.5)), fit.Predict(0).ProbabilityAbove(1), Tolerance);
    }

    // ----- answers with many digits ------

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(3600, 1.7e9, 1e-6)] // hours in a timestamp of seconds, and a millionth
    [InlineData(1e-6, 0, 1e6)]
    [InlineData(1, 1e6, 1)]
    public void Results_WhenThereAreSeveralInputs_AgreeWithManyDigits(double unitA, double startA, double unitB)
    {
        // Newton's method with 50 digits, in mpmath, for the plain a and b. coxph in R 4.6 agrees
        var (a, b, times) = Trial();
        var x = Matrix<double>.Create(a.Length, 2, (i, j) => j == 0 ? startA + unitA * a[i] : unitB * b[i]);

        var fit = CoxRegression.Fit(x, times);

        Assert.Equal(0.18660512208632355, fit.Slopes[0] * unitA, Tolerance);
        Assert.Equal(0.1075730442613401, fit.Slopes[1] * unitB, Tolerance);
        Assert.Equal(0.17418833481331408, fit.StandardErrorOfSlope(0) * unitA, Tolerance);
        Assert.Equal(0.13881510920895775, fit.StandardErrorOfSlope(1) * unitB, Tolerance);
        Assert.Equal(-18.681231551932092, fit.LogLikelihood, 1e-12);
        Assert.Equal(1.38575694168677, fit.TestSlopes(..).Statistic, 1e-11);
        var curve = fit.Predict(x.Row(0));
        Assert.Equal(0.58005356731995734, curve.ProbabilityAbove(5), Tolerance);
        Assert.Equal(0.15693473142115567, curve.ProbabilityAbove(14), Tolerance);

        // 1.959964 is the 97.5% quantile of a standard normal
        var z = 0.18660512208632355 / 0.17418833481331408;
        var test = fit.TestSlope(0);
        Assert.Equal(z, test.Statistic, Tolerance);
        Assert.Equal(2 * Normal.FromStandardDeviation(0, 1).ProbabilityAbove(z), test.PValue, Tolerance);
        var interval = fit.ConfidenceIntervalForSlope(0, 0.95);
        Assert.Equal(0.18660512208632355 - 1.959963984540054 * 0.17418833481331408, interval.Lower * unitA, 1e-7);
        Assert.Equal(0.18660512208632355 + 1.959963984540054 * 0.17418833481331408, interval.Upper * unitA, 1e-7);
    }

    // ----- what does not change the answer ------

    [Fact]
    public void Results_WhenTheOrderOrTheClockChanges_StayTheSame()
    {
        var random = new Random(1);
        for (var sample = 0; sample < 40; sample++)
        {
            var (x, times) = Sample(count: 40, months: sample % 2 == 0, random);
            var fit = CoxRegression.Fit(x, times);

            int[] order = [.. Enumerable.Range(0, times.Length)];
            random.Shuffle(order);
            var shuffled = CoxRegression.Fit(
                Matrix<double>.Create(x.Rows, 2, (i, j) => x[order[i], j]), [.. order.Select(i => times[i])]);

            // only the order of the times counts, so the square of each gives the same slopes
            var squared = CoxRegression.Fit(x, [.. times.Select(time =>
                time.IsEvent ? EventAt(time.Time * time.Time) : CensoredAt(time.Time * time.Time))]);

            foreach (var other in new[] { shuffled, squared })
            {
                AssertClose(fit.Slopes.AsSpan(), other.Slopes, Tolerance);
                Assert.Equal(fit.StandardErrorOfSlope(1), other.StandardErrorOfSlope(1), Tolerance);
                Assert.Equal(fit.LogLikelihood, other.LogLikelihood, 1e-10);
            }

            var middle = times[7].Time;
            Assert.Equal(
                fit.Predict([1, 1]).ProbabilityAbove(middle),
                squared.Predict([1, 1]).ProbabilityAbove(middle * middle),
                Tolerance);
        }
    }

    [Fact]
    public void Fit_WhenRowsAreRepeated_AgreesWithTheRowsWrittenOut()
    {
        var random = new Random(5);
        for (var sample = 0; sample < 50; sample++)
        {
            var (x, times) = Sample(count: 40, months: sample % 2 == 0, random);
            int[] repeats = [.. times.Select(_ => random.Next(5))];
            int[] rows = [.. repeats.SelectMany((count, i) => Enumerable.Repeat(i, count))];
            var expected = CoxRegression.Fit(
                Matrix<double>.Create(rows.Length, 2, (i, j) => x[rows[i], j]), [.. rows.Select(i => times[i])]);

            // what a row holds that was not seen does not matter
            for (var i = 0; i < times.Length; i++)
            {
                if (repeats[i] == 0) (x[i, 0], times[i]) = (double.NaN, EventAt(1e9));
            }

            var fit = CoxRegression.Fit(x, times, repeats);

            AssertClose(expected.Slopes.AsSpan(), fit.Slopes, Tolerance);
            Assert.Equal(expected.StandardErrorOfSlope(0), fit.StandardErrorOfSlope(0), Tolerance);
            Assert.Equal(expected.LogLikelihood, fit.LogLikelihood, Tolerance);
            Assert.Equal(expected.TestSlopes(1..).Statistic, fit.TestSlopes(1..).Statistic, Tolerance);
            var last = expected.Predict([0, 0]).LastTime;
            Assert.Equal(last, fit.Predict([0, 0]).LastTime);
            Assert.Equal(
                expected.Predict([0, 0]).ProbabilityAbove(last), fit.Predict([0, 0]).ProbabilityAbove(last), Tolerance);
        }
    }

    [Fact]
    public void Fit_WhenSubjectsAreCensoredBeforeTheFirstEvent_LearnsNothingFromThem()
    {
        SurvivalTime[] times = [EventAt(1), EventAt(2), CensoredAt(3)];

        // nor from how far away they are, which would leave the others almost equal in units of the spread
        var expected = CoxRegression.Fit([1, 0, 1], times);
        foreach (var early in new[] { 100, 1e6, 1e15 })
        {
            var fit = CoxRegression.Fit([early, 1, 0, 1], [CensoredAt(0.5), .. times]);

            Assert.Equal(expected.Slopes[0], fit.Slopes[0], Tolerance);
            Assert.Equal(expected.StandardErrorOfSlope(0), fit.StandardErrorOfSlope(0), Tolerance);
            Assert.Equal(expected.TestSlopes(..).PValue, fit.TestSlopes(..).PValue, Tolerance);
            Assert.Equal(expected.Predict(1).ProbabilityAbove(2), fit.Predict(1).ProbabilityAbove(2), Tolerance);
        }

        // here only the one who left early differs
        var error = Assert.Throws<CalculationException>(
            () => CoxRegression.Fit([1, 0, 0, 0], [CensoredAt(0.5), .. times]));
        Assert.StartsWith("Only those still at risk at the first event, at 1,", error.Message);
        Assert.Contains("Input 0 is the same at every point", error.Message);
    }

    [Fact]
    public void Fit_WhenTheTimesAreCutInTwo_MultipliesTheTwoLikelihoods()
    {
        // this is how the remarks check the assumption: everybody censored at 3, and then those with more than 3
        var (x, times) = Sample(count: 100, months: true, new Random(4));
        int[] later = [.. Enumerable.Range(0, times.Length).Where(i => times[i].Time > 3)];

        var all = CoxRegression.Fit(x, times);
        var early = CoxRegression.Fit(x, [.. times.Select(time => time.Time > 3 ? CensoredAt(3) : time)]);
        var late = CoxRegression.Fit(
            Matrix<double>.Create(later.Length, 2, (i, j) => x[later[i], j]), [.. later.Select(i => times[i])]);

        // with slopes of 0, the log likelihood is what TestSlopes compares with
        static double Without(CoxRegression fit) => fit.LogLikelihood - fit.TestSlopes(..).Statistic / 2;
        Assert.Equal(Without(all), Without(early) + Without(late), 1e-10);
        Assert.InRange(all.LogLikelihood, double.NegativeInfinity, early.LogLikelihood + late.LogLikelihood);
    }

    // ----- samples without an answer ------

    [Theory]
    [InlineData(1)]
    [InlineData(1e-6)]
    [InlineData(1e6)]
    public void Fit_OfEveryWayToGiveFiveSubjectsEvents_RefusesThoseWithoutAnAnswer(double unit)
    {
        // the times are 1, 2, 2, 3 and 4, and x is 0, 1, 1, 2 and 3 in any order. A slope can rise for ever if nobody
        // at risk has a larger x than the one who has the event, and fall for ever if nobody has a smaller one. If both
        // hold, everybody at risk has the same x
        double[] times = [1, 2, 2, 3, 4];
        var orders =
            from code in Enumerable.Range(0, 1024)
            let x = new[] { 256, 64, 16, 4, 1 }.Select(power => code / power % 4).ToArray()
            where x.Order().SequenceEqual([0, 1, 1, 2, 3])
            select x;
        var (refused, fitted) = (0, 0);
        foreach (var order in orders)
        {
            for (var events = 1; events < 32; events++)
            {
                SurvivalTime[] subjects =
                    [.. times.Select((time, i) => (events >> i) % 2 == 1 ? EventAt(time) : CensoredAt(time))];
                int[] differences =
                [
                    .. from i in Enumerable.Range(0, 5)
                       from j in Enumerable.Range(0, 5)
                       where subjects[i].IsEvent && times[j] >= times[i]
                       select order[j] - order[i]
                ];
                var hasAnswer = differences.Any(d => d > 0) && differences.Any(d => d < 0);
                double[] x = [.. order.Select(value => unit * value)];

                if (!hasAnswer)
                {
                    Assert.Throws<CalculationException>(() => CoxRegression.Fit(x, subjects));
                    refused++;
                    continue;
                }

                Assert.True(double.IsFinite(CoxRegression.Fit(x, subjects).StandardErrorOfSlope(0)));
                fitted++;
            }
        }

        // linprog of SciPy counts the same
        Assert.Equal((532, 1328), (refused, fitted));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1e-6, 0)]
    [InlineData(1e6, 0)]
    [InlineData(1, 1e6)]
    public void Fit_OfSmallTablesWithTwoInputs_RefusesThoseWithoutAnAnswer(double unit, double start)
    {
        // a move (a, b) of the slopes can go on for ever if a * dx0 + b * dx1 is at most 0 for the difference of each
        // subject at risk from the one who has the event. If there are such moves, one is at a right angle to one of
        // the differences. In whole numbers nothing is rounded
        var random = new Random(2);
        var (refused, fitted) = (0, 0);
        for (var sample = 0; sample < 400; sample++)
        {
            var count = random.Next(5, 13);
            int[][] x = [.. Enumerable.Range(0, count).Select(_ => new[] { random.Next(-2, 3), random.Next(-2, 3) })];
            SurvivalTime[] times = [.. Enumerable.Range(0, count).Select(i =>
            {
                double time = sample % 2 == 0 ? random.Next(1, 8) : 6 - x[i][0] - x[i][1] + random.Next(2);
                return i == 0 || random.Next(3) > 0 ? EventAt(time) : CensoredAt(time);
            })];
            int[] repeats = [.. times.Select(_ => random.Next(6) == 0 ? 1000 : random.Next(1, 4))];
            (int A, int B)[] differences =
            [
                .. from i in Enumerable.Range(0, count)
                   from j in Enumerable.Range(0, count)
                   where times[i].IsEvent && times[j].Time >= times[i].Time
                   select (x[j][0] - x[i][0], x[j][1] - x[i][1])
            ];
            var moves = differences
                .Where(d => d != (0, 0))
                .SelectMany(d => new[] { (A: d.B, B: -d.A), (A: -d.B, B: d.A) });
            var hasAnswer = differences.Any(d => d != (0, 0))
                && !moves.Any(move => differences.All(d => move.A * d.A + move.B * d.B <= 0));

            var table = Matrix<double>.Create(count, 2, (i, j) => j == 0 ? start + unit * x[i][0] : x[i][1]);
            if (hasAnswer)
            {
                Assert.True(double.IsFinite(CoxRegression.Fit(table, times, repeats).LogLikelihood));
                fitted++;
            }
            else
            {
                Assert.Throws<CalculationException>(() => CoxRegression.Fit(table, times, repeats));
                refused++;
            }
        }

        Assert.InRange(refused, 100, 300);
        Assert.InRange(fitted, 100, 300);
    }

    [Fact]
    public void Fit_WhenAnInputPutsTheEventsInOrder_NamesIt()
    {
        // the subject with the largest input 1 always comes first, in units so small that its slope would be large
        var x = Matrix<double>.From([[3, 5e-6], [1, 4e-6], [4, 3e-6], [1, 2e-6], [5, 1e-6]]);
        SurvivalTime[] times = [EventAt(1), EventAt(2), EventAt(3), CensoredAt(4), EventAt(5)];

        var error = Assert.Throws<CalculationException>(() => CoxRegression.Fit(x, times));
        Assert.StartsWith("Input 1 puts the events in order without a mistake", error.Message);

        // one large repeat does not hide it
        error = Assert.Throws<CalculationException>(() => CoxRegression.Fit(x, times, [1, 1_000_000, 1, 3, 1]));
        Assert.StartsWith("Input 1 puts the events in order without a mistake", error.Message);
    }

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Fit_WhenOnlyATinyGapIsOutOfOrder_FindsTheSteepSlope(double unit)
    {
        // the largest x comes first at each event but the second, where the next one is larger by the gap
        foreach (var gap in new[] { 1e-6, 1e-3 })
        {
            double[] x = [2 * unit, unit, unit * (1 + gap), 0];
            SurvivalTime[] times = [EventAt(1), EventAt(2), EventAt(3), CensoredAt(4)];

            var slope = CoxRegression.Fit(x, times).Slopes[0] * unit;

            // at the top, what x of each event has above the mean of those at risk adds up to 0
            double above = 0;
            for (var i = 0; i < 3; i++)
            {
                double[] risks = [.. x[i..].Select(value => Math.Exp(slope * (value - x[i]) / unit))];
                above += risks.Zip(x[i..], (risk, value) => risk * (x[i] - value) / unit).Sum() / risks.Sum();
            }

            Assert.InRange(slope, 5, 20);
            Assert.Equal(0, above, 1e-12);

            // the other way round nothing is out of order
            (x[1], x[2]) = (x[2], x[1]);
            Assert.Throws<CalculationException>(() => CoxRegression.Fit(x, times));
        }
    }

    // ----- arguments that cannot be ------

    [Fact]
    public void Fit_WhenArgumentsDoNotFit_NamesTheProblem()
    {
        SurvivalTime[] times = [EventAt(1), EventAt(2), CensoredAt(3)];

        AssertThrows("x has 2 subjects, but times has 3", () => CoxRegression.Fit([1, 2], times));
        AssertThrows("x[1] is NaN", () => CoxRegression.Fit([1, double.NaN, 2], times));
        AssertThrows("At least one input is required", () => CoxRegression.Fit(new Matrix<double>(3, 0), times));
        AssertThrows("At least 2 subjects are required", () => CoxRegression.Fit([1], times[..1]));
        AssertThrows("Every time is censored", () => CoxRegression.Fit([1, 2], [CensoredAt(1), CensoredAt(2)]));
        AssertThrows("Every time is censored", () => CoxRegression.Fit([1, 0, 2], times, [0, 0, 3]));
        AssertThrows("repeats[1] is -1", () => CoxRegression.Fit([1, 0, 2], times, [1, -1, 3]));
        AssertThrows("times has 3 values, but repeats has 0", () => CoxRegression.Fit([1, 0, 2], times, []));

        var dependent = Matrix<double>.From([[0, 32], [10, 50], [20, 68]]);
        var error = Assert.Throws<CalculationException>(() => CoxRegression.Fit(dependent, times));
        Assert.Contains("a linear combination of the others", error.Message);

        static void AssertThrows(string message, Action fit) =>
            Assert.StartsWith(message, Assert.ThrowsAny<ArgumentException>(fit).Message);
    }

    [Fact]
    public void Questions_WhenTheyDoNotFitTheModel_Throw()
    {
        var fit = CoxRegression.Fit([1, 0, 1], [EventAt(1), EventAt(2), CensoredAt(3)]);

        Assert.Throws<ArgumentException>("x", () => fit.Predict([1, 2]));
        Assert.Throws<ArgumentException>("x", () => fit.Predict(double.NaN));
        Assert.Throws<ArgumentException>("x", () => fit.HazardRatio([1, 2], [1]));
        Assert.Throws<ArgumentException>("reference", () => fit.HazardRatio([1], [1, 2]));
        Assert.Throws<ArgumentException>("reference", () => fit.HazardRatio(1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>("input", () => fit.StandardErrorOfSlope(1));
        Assert.Throws<ArgumentOutOfRangeException>("input", () => fit.TestSlope(-1));
        Assert.Throws<ArgumentOutOfRangeException>("inputs", () => fit.TestSlopes(1..));
        Assert.Throws<ArgumentOutOfRangeException>("confidence", () => fit.ConfidenceIntervalForSlope(0, 95));
    }

    [Fact]
    public void Results_WhenSlopesOrInputsAreChanged_StayThoseOfTheFit()
    {
        var (x, times) = Sample(count: 40, months: false, new Random(8));
        var fit = CoxRegression.Fit(x, times);
        var (ratio, test) = (fit.HazardRatio([1, 0], [0, 0]), fit.TestSlopes(..1));

        fit.Slopes[0] = 100;
        x[0, 0] = 100;
        times[0] = CensoredAt(0);

        Assert.Equal(ratio, fit.HazardRatio([1, 0], [0, 0]));
        Assert.Equal(test.PValue, fit.TestSlopes(..1).PValue);
        Assert.Equal(Math.Log(ratio), fit.TestSlope(0).Statistic * fit.StandardErrorOfSlope(0), Tolerance);
    }

    // ----- many samples ------

    [Fact]
    public void Intervals_WhenRepeatedForManySamples_ContainTheTruthAsOftenAsTheySay()
    {
        // the slopes of Sample are 0.7 and 0, and where both inputs are 0 the curve is e^(-t)
        const int Samples = 400;
        var random = new Random(1);
        var (hits, falseAlarms, sum) = (0, 0, 0.0);
        for (var sample = 0; sample < Samples; sample++)
        {
            var (x, times) = Sample(count: 100, months: false, random);
            var fit = CoxRegression.Fit(x, times);

            var slope = fit.ConfidenceIntervalForSlope(0, 0.9);
            if (slope.Lower <= 0.7 && 0.7 <= slope.Upper) hits++;
            if (fit.TestSlopes(1..).PValue <= 0.1) falseAlarms++;
            sum += fit.Predict([0, 0]).ProbabilityAbove(1);
        }

        AssertShare(0.9, hits, Samples);
        AssertShare(0.1, falseAlarms, Samples);
        Assert.Equal(Math.Exp(-1), sum / Samples, 0.01); // one curve has an error of about 0.06
    }

    [Fact]
    public void CrossValidation_OfAProbability_AgreesWithAFitToTheOthers()
    {
        var (x, times) = Sample(count: 20, months: false, new Random(3));
        var time = times.Min(one => one.Time);

        var predicted = CrossValidation.Predict(x, times, folds: 20, new Random(1), (x, times) =>
        {
            var fit = CoxRegression.Fit(x, times);
            return point => fit.HazardRatio(point, [0, 0]);
        });

        var others = Matrix<double>.Create(19, 2, (i, j) => x[i + 1, j]);
        Assert.Equal(CoxRegression.Fit(others, times[1..]).HazardRatio(x.Row(0), [0, 0]), predicted[0], Tolerance);
    }

    /// <summary>
    /// Two standard normal inputs. The hazard is e^(0.7 * x0), and about a third are censored, at times up to 3. In
    /// months, a time is a whole number of sixths, so many are equal.
    /// </summary>
    private static (Matrix<double> X, SurvivalTime[] Times) Sample(int count, bool months, Random random)
    {
        var normal = Normal.FromStandardDeviation(0, 1);
        var x = Matrix<double>.Create(count, 2, (_, _) => normal.Sample(random));
        var times = new SurvivalTime[count];
        for (var i = 0; i < count; i++)
        {
            var time = -Math.Log(1 - random.NextDouble()) / Math.Exp(0.7 * x[i, 0]);
            var end = 3 * random.NextDouble();
            var seen = months ? Math.Ceiling(6 * Math.Min(time, end)) : Math.Min(time, end);
            times[i] = time < end ? EventAt(seen) : CensoredAt(seen);
        }

        return (x, times);
    }

    private static (int[] A, int[] B, SurvivalTime[] Times) Trial() =>
    (
        [2, 3, 5, 1, 7, 4, 3, 6, 2, 8, 4, 6, 1, 7],
        [7, 1, 4, 3, 2, 8, 5, 6, 2, 3, 5, 1, 6, 7],
        [
            EventAt(3), CensoredAt(5), EventAt(5), EventAt(5), EventAt(2), CensoredAt(9), EventAt(8), CensoredAt(2),
            EventAt(12), EventAt(1), EventAt(8), CensoredAt(14), EventAt(14), EventAt(3)
        ]
    );
}

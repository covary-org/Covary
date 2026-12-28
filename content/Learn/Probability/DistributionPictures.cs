using Covary.Numerics.Distributions;
using Covary.Numerics.Sampling;
using Covary.Plots;

namespace Covary.Lessons;

/// <summary>Pictures that several of the lessons on distributions share, so that their own code stays short.</summary>
internal static class DistributionPictures
{
    /// <summary>A density with a line at its mean. The caller fixes the axes, so that a reader sees it move.</summary>
    public static Plot Density(IContinuousDistribution distribution, double from, double to, double top)
    {
        var plot = new Plot { XLabel = "x", YLabel = "Density", XLimits = (from, to), YLimits = (0, top) };
        plot.FillUnder(distribution.Density, from, to);
        plot.Function(distribution.Density, from, to, color: PlotColor.Blue);
        plot.LineAtX(distribution.Mean, label: "Mean", PlotColor.Rust);
        return plot;
    }

    /// <summary>The probabilities of whole numbers from first to last, with a line at the mean.</summary>
    public static Plot Bars(Func<int, double> probability, int first, int last, double mean, string xLabel)
    {
        var plot = new Plot { XLabel = xLabel, YLabel = "Probability" };
        AddBars(plot, probability, first, last, label: null);
        plot.LineAtX(mean, label: "Mean", PlotColor.Rust);
        return plot;
    }

    /// <summary>A binomial distribution with a mean of 4, and the Poisson distribution that it approaches.</summary>
    public static Plot BinomialAndPoisson(int trials)
    {
        var binomial = new Binomial(trials, 4.0 / trials);
        var poisson = new Poisson(4);
        double[] counts = [.. Enumerable.Range(0, 13)];

        var plot = new Plot { XLabel = "Events", YLabel = "Probability", YLimits = (0, 0.45) };
        AddBars(plot, binomial.Probability, 0, 12, label: "Binomial");
        plot.Scatter(counts, [.. counts.Select(k => poisson.Probability((int)k))], label: "Poisson", PlotColor.Rust);
        return plot;
    }

    /// <summary>
    /// Bortkiewicz's counts of Prussian soldiers killed by horse kicks, in 200 corps-years, and the counts that a
    /// Poisson distribution with the same mean expects.
    /// </summary>
    public static Plot HorseKicks()
    {
        double[] deaths = [0, 1, 2, 3, 4];
        var poisson = new Poisson(0.61);

        var plot = new Plot { XLabel = "Deaths in a year", YLabel = "Corps-years" };
        plot.Bars(deaths, [109, 65, 22, 3, 1], label: "Observed", PlotColor.Blue);
        plot.Scatter(
            deaths, [.. deaths.Select(k => 200 * poisson.Probability((int)k))], label: "Poisson", PlotColor.Rust);
        return plot;
    }

    /// <summary>Five evenly spaced probabilities, each followed across to a cumulative curve and down to x.</summary>
    public static Plot InverseTransform()
    {
        var exponential = new Exponential(1);
        var plot = new Plot { XLabel = "x", YLabel = "Cumulative probability", XLimits = (0, 4), YLimits = (0, 1) };
        plot.Function(exponential.CumulativeProbability, 0, 4, color: PlotColor.Blue);
        foreach (var u in new[] { 0.1, 0.3, 0.5, 0.7, 0.9 })
        {
            var x = exponential.Quantile(u);
            plot.Segment((0, u), (x, u), PlotColor.Rust);
            plot.Arrow((x, u), (x, 0), PlotColor.Rust);
        }
        return plot;
    }

    /// <summary>How many events have happened by each moment, if the waits between them are exponential.</summary>
    public static Plot EventsSoFar(double rate, double minutes)
    {
        var wait = new Exponential(rate);
        var random = new PhiloxRandom(seed: 3);
        List<double> times = [0];
        List<double> counts = [0];
        for (var time = wait.Sample(random); time < minutes; time += wait.Sample(random))
        {
            times.AddRange([time, time]);
            counts.AddRange([counts[^1], counts[^1] + 1]);
        }
        times.Add(minutes);
        counts.Add(counts[^1]);

        var plot = new Plot { XLabel = "Minutes", YLabel = "Events so far" };
        plot.Function(time => rate * time, 0, minutes, label: "Average", color: PlotColor.Rust);
        plot.Line([.. times], [.. counts], label: "Events", PlotColor.Blue);
        return plot;
    }

    /// <summary>The wait for the 1st, 2nd, 5th and 10th event, if one happens each minute on average.</summary>
    public static Plot WaitsForSeveralEvents()
    {
        var plot = new Plot { XLabel = "Minutes", YLabel = "Density", XLimits = (0, 20), YLimits = (0, 1) };
        (int Shape, PlotColor Color)[] curves =
            [(1, PlotColor.Blue), (2, PlotColor.Rust), (5, PlotColor.Green), (10, PlotColor.Ink)];
        foreach (var (shape, color) in curves)
        {
            plot.Function(new Gamma(shape, rate: 1).Density, 0, 20, label: $"Shape {shape}", color: color);
        }
        return plot;
    }

    /// <summary>What a Beta(2, 2) prior becomes once 70% of the trials have succeeded.</summary>
    public static Plot PriorAndPosterior(int trials)
    {
        var successes = 0.7 * trials;
        var plot = new Plot { XLabel = "p", YLabel = "Density", XLimits = (0, 1), YLimits = (0, 9) };
        plot.Function(new Beta(2, 2).Density, 0, 1, label: "Prior", color: PlotColor.Rust);
        plot.Function(
            new Beta(2 + successes, 2 + trials - successes).Density, 0, 1, label: "Posterior", color: PlotColor.Blue);
        return plot;
    }

    /// <summary>A t distribution on top of the standard normal distribution.</summary>
    public static Plot StudentTAndNormal(double degreesOfFreedom)
    {
        var normal = Normal.FromStandardDeviation(mean: 0, standardDeviation: 1);
        var plot = new Plot { XLabel = "t", YLabel = "Density", XLimits = (-5, 5), YLimits = (0, 0.42) };
        plot.Function(normal.Density, -5, 5, label: "Standard normal", color: PlotColor.Rust);
        plot.Function(new StudentT(degreesOfFreedom).Density, -5, 5, label: "Student's t", color: PlotColor.Blue);
        return plot;
    }

    /// <summary>The density of a log-normal distribution whose logarithm has a mean of 0.</summary>
    public static Plot MedianAndMean(double sigma)
    {
        var distribution = new LogNormal(Normal.FromStandardDeviation(mean: 0, standardDeviation: sigma));
        var plot = new Plot { XLabel = "x", YLabel = "Density", XLimits = (0, 5), YLimits = (0, 2.2) };
        plot.FillUnder(distribution.Density, 0, 5);
        plot.Function(distribution.Density, 0, 5, color: PlotColor.Blue);
        plot.LineAtX(distribution.Quantile(0.5), label: "Median", PlotColor.Green);
        plot.LineAtX(distribution.Mean, label: "Mean", PlotColor.Rust);
        return plot;
    }

    private static void AddBars(Plot plot, Func<int, double> probability, int first, int last, string? label)
    {
        double[] values = [.. Enumerable.Range(first, last - first + 1)];
        plot.Bars(values, [.. values.Select(value => probability((int)value))], label, PlotColor.Blue);
    }
}

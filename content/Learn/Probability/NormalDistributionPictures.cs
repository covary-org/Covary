using Covary.Numerics.Distributions;
using Covary.Numerics.Sampling;
using Covary.Plots;

namespace Covary.Lessons;

/// <summary>The pictures of the lesson on the normal distribution, so that its own code stays short.</summary>
internal static class NormalDistributionPictures
{
    /// <summary>The bell curve. The axes stay the same, so that a reader sees it move and change its width.</summary>
    public static Plot Bell(double mean, double standardDeviation)
    {
        var normal = Normal.FromStandardDeviation(mean, standardDeviation);
        var plot = new Plot { XLabel = "x", YLabel = "Density", XLimits = (-8, 8), YLimits = (0, 0.85) };
        plot.FillUnder(normal.Density, -8, 8);
        plot.Function(normal.Density, -8, 8, color: PlotColor.Blue);
        plot.LineAtX(mean, label: "Mean", PlotColor.Rust);
        return plot;
    }

    /// <summary>The area under the curve between two values.</summary>
    public static Plot Area(Normal normal, double from, double to)
    {
        var (low, high) = Ends(normal);
        var plot = new Plot { XLabel = "Height (cm)", YLabel = "Density" };
        plot.FillUnder(normal.Density, from, to);
        plot.Function(normal.Density, low, high, color: PlotColor.Blue);
        plot.Text(((from + to) / 2, normal.Density(normal.Mean) / 2), "34%");
        return plot;
    }

    /// <summary>How much lies within 1, 2 and 3 standard deviations of the mean.</summary>
    public static Plot ThreeWidths()
    {
        var normal = Normal.FromStandardDeviation(mean: 0, standardDeviation: 1);
        var plot = new Plot
        {
            XLabel = "Standard deviations from the mean",
            YLabel = "Density",
            XLimits = (-4.5, 4.5),
            YLimits = (0, 0.68),
        };

        // the widest first, because the next ones are drawn on top
        plot.FillUnder(normal.Density, -3, 3, fill: PlotColor.FromHex("#e3e9fb"));
        plot.FillUnder(normal.Density, -2, 2, fill: PlotColor.FromHex("#b9c7f3"));
        plot.FillUnder(normal.Density, -1, 1, fill: PlotColor.FromHex("#8ba0e8"));
        plot.Function(normal.Density, -4, 4, color: PlotColor.Blue);

        (double Width, string Share)[] rows = [(1, "68%"), (2, "95%"), (3, "99.7%")];
        foreach (var (width, share) in rows)
        {
            var height = 0.38 + 0.08 * width;
            plot.Arrow((0, height), (-width, height));
            plot.Arrow((0, height), (width, height));
            plot.Text((width + 0.8, height), share);
        }
        return plot;
    }

    /// <summary>The probability of each total of the dice, with a normal curve of the same mean and spread.</summary>
    public static Plot Dice(int count)
    {
        // the probability of each total, starting with no dice and a total of 0
        double[] probabilities = [1];
        for (var dice = 0; dice < count; dice++)
        {
            var next = new double[probabilities.Length + 6];
            for (var total = 0; total < probabilities.Length; total++)
            {
                for (var face = 1; face <= 6; face++) next[total + face] += probabilities[total] / 6;
            }
            probabilities = next;
        }

        // one die has the mean 3.5 and the variance 35/12, and both add up
        var bell = Normal.FromVariance(3.5 * count, 35.0 / 12 * count);
        double[] totals = [.. Enumerable.Range(count, 5 * count + 1)];

        var plot = new Plot { XLabel = "Total", YLabel = "Probability" };
        plot.Bars(totals, probabilities[count..], label: "Dice", PlotColor.Blue);
        plot.Function(bell.Density, count - 0.5, 6 * count + 0.5, label: "Normal distribution", color: PlotColor.Rust);
        return plot;
    }

    /// <summary>Random values from the distribution, counted in bins, with its curve.</summary>
    public static Plot Samples(Normal normal, int count)
    {
        var (low, high) = Ends(normal);
        var plot = new Plot { XLabel = "Height (cm)", YLabel = "Density" };
        plot.Histogram(
            normal.Sample(new PhiloxRandom(seed: 1), count),
            bins: 30,
            density: true,
            label: "Random values",
            PlotColor.Apricot);
        plot.Function(normal.Density, low, high, label: "Normal distribution", color: PlotColor.Blue);
        return plot;
    }

    private static (double Low, double High) Ends(Normal normal) =>
        (normal.Mean - 4 * normal.StandardDeviation, normal.Mean + 4 * normal.StandardDeviation);
}

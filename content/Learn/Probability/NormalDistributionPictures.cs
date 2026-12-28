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

    /// <summary>The first few heights, each as a dot. People of about the same height stack up.</summary>
    public static Plot Dots(int people)
    {
        // each dot goes in the middle of its 2 cm, on top of the ones that are there already
        var stacks = new Dictionary<double, int>();
        var x = new double[people];
        var y = new double[people];
        for (var i = 0; i < people; i++)
        {
            x[i] = 2 * Math.Floor(People[i] / 2) + 1;
            y[i] = stacks[x[i]] = stacks.GetValueOrDefault(x[i]) + 1;
        }

        var plot = NewHeightPlot("People");
        plot.YLimits = (0, Math.Max(5, y.Max() + 1));
        plot.Scatter(x, y, color: PlotColor.Blue);
        return plot;
    }

    /// <summary>How many of the first people are in each 2 cm.</summary>
    public static Plot Bars(int people)
    {
        double[] middles = [.. Enumerable.Range(0, 25).Select(i => 146.0 + 2 * i)];
        double[] counts = [.. middles.Select(middle =>
            (double)People.Take(people).Count(height => height >= middle - 1 && height < middle + 1))];

        var plot = NewHeightPlot("People");
        plot.Bars(middles, counts, color: PlotColor.Blue);
        return plot;
    }

    /// <summary>All the people, as bars with an area of 1, under the curve that they follow.</summary>
    public static Plot BarsAndCurve()
    {
        var plot = NewHeightPlot("Density");
        plot.Histogram(People, bins: 40, density: true, label: "10,000 people", PlotColor.Apricot);
        plot.Function(Heights.Density, 145, 195, label: "Normal distribution", color: PlotColor.Blue);
        return plot;
    }

    /// <summary>The area under the curve between two heights, with its share of the whole area.</summary>
    public static Plot Area(double from, double to, string share)
    {
        var plot = NewHeightPlot("Density");
        plot.FillUnder(Heights.Density, from, to);
        plot.Function(Heights.Density, 145, 195, color: PlotColor.Blue);
        plot.Text(((from + to) / 2, 0.025), share);
        return plot;
    }

    /// <summary>The area within some standard deviations of the mean, with an arrow for each one.</summary>
    public static Plot Within(int deviations, string share)
    {
        var plot = Area(170 - 7 * deviations, 170 + 7 * deviations, share);
        plot.YLimits = (0, 0.068);
        for (var i = 0; i < deviations; i++)
        {
            plot.Arrow((170 + 7 * i, 0.062), (177 + 7 * i, 0.062), PlotColor.Rust);
            plot.Arrow((170 - 7 * i, 0.062), (163 - 7 * i, 0.062), PlotColor.Rust);
        }
        return plot;
    }

    /// <summary>Two steps of one standard deviation, from the mean to 184 cm.</summary>
    public static Plot StepsFromTheMean()
    {
        var plot = NewHeightPlot("Density");
        plot.YLimits = (0, 0.075);
        plot.FillUnder(Heights.Density, 184, 195);
        plot.Function(Heights.Density, 145, 195, color: PlotColor.Blue);
        plot.Segment((170, 0), (170, 0.062), PlotColor.Rust);
        plot.Segment((184, 0), (184, 0.062), PlotColor.Rust);
        plot.Arrow((170, 0.062), (177, 0.062), PlotColor.Rust);
        plot.Arrow((177, 0.062), (184, 0.062), PlotColor.Rust);
        plot.Text((173.5, 0.068), "1", PlotColor.Rust);
        plot.Text((180.5, 0.068), "2", PlotColor.Rust);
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

    // made-up people, and the same ones in every picture
    private static readonly Normal Heights = Normal.FromStandardDeviation(mean: 170, standardDeviation: 7);
    private static readonly double[] People = Heights.Sample(new PhiloxRandom(seed: 1), 10_000);

    // every picture of the heights has the same x axis, so that a reader can compare them
    private static Plot NewHeightPlot(string yLabel) =>
        new() { XLabel = "Height (cm)", YLabel = yLabel, XLimits = (145, 195) };
}

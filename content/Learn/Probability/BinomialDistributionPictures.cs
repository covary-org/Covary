using Covary.Numerics.Distributions;
using Covary.Plots;

namespace Covary.Lessons;

/// <summary>The pictures of the lesson on the binomial distribution, so that its own code stays short.</summary>
internal static class BinomialDistributionPictures
{
    /// <summary>All eight results of three trials, in a column for each number of successes.</summary>
    public static Plot Sequences()
    {
        string[][] columns = [["FFF"], ["SFF", "FSF", "FFS"], ["SSF", "SFS", "FSS"], ["SSS"]];

        var plot = new Plot { Axes = false, EqualScales = true, XLimits = (-0.4, 15.4), YLimits = (-1.8, 5.2) };
        for (var successes = 0; successes < columns.Length; successes++)
        {
            var left = 4.0 * successes;
            for (var row = 0; row < columns[successes].Length; row++)
            {
                for (var trial = 0; trial < 3; trial++)
                {
                    var letter = columns[successes][row][trial];
                    var isSuccess = letter == 'S';
                    var corner = (left + trial, 1.5 * row);
                    plot.Rectangle(corner, 1, 1, isSuccess ? PlotColor.Blue : PlotColor.Apricot, PlotColor.White);
                    var ink = isSuccess ? PlotColor.White : PlotColor.Ink;
                    plot.Text((left + trial + 0.5, 1.5 * row + 0.5), $"{letter}", ink);
                }
            }
            plot.Text((left + 1.5, -0.9), $"k = {successes}");
        }
        return plot;
    }

    /// <summary>The probability of each number of successes, with a line at the mean.</summary>
    public static Plot Probabilities(int trials, double p)
    {
        var binomial = new Binomial(trials, p);
        var plot = NewPlot(binomial, trials);
        plot.LineAtX(binomial.Mean, label: "Mean", PlotColor.Rust);
        return plot;
    }

    /// <summary>The same bars, under the normal distribution with the same mean and variance.</summary>
    public static Plot NormalCurve(int trials, double p)
    {
        var binomial = new Binomial(trials, p);
        var normal = Normal.FromVariance(binomial.Mean, binomial.Variance);

        // far enough to show the curve on both sides, also where it goes below 0
        var from = normal.Mean - 4 * normal.StandardDeviation;
        var to = normal.Mean + 5 * normal.StandardDeviation;
        var plot = NewPlot(binomial, last: Math.Min(trials, (int)to));
        plot.Function(normal.Density, from, to, label: "Normal distribution", color: PlotColor.Rust);
        return plot;
    }

    private static Plot NewPlot(Binomial binomial, int last)
    {
        double[] counts = [.. Enumerable.Range(0, last + 1)];
        double[] probabilities = [.. counts.Select(count => binomial.Probability((int)count))];
        var plot = new Plot { XLabel = "Successes", YLabel = "Probability" };
        plot.Bars(counts, probabilities, label: "Binomial", PlotColor.Blue);
        return plot;
    }
}

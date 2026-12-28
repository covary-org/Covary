using Covary.Numerics.Distributions;
using Covary.Numerics.Sampling;
using Covary.Plots;

namespace Covary.Lessons;

/// <summary>The pictures of the lesson on the Bernoulli distribution, so that its own code stays short.</summary>
internal static class BernoulliDistributionPictures
{
    /// <summary>The two probabilities. The y axis stays the same, so that a reader sees them trade places.</summary>
    public static Plot Probabilities(double p)
    {
        var trial = new Bernoulli(p);
        var plot = new Plot { XLabel = "Outcome", YLabel = "Probability", YLimits = (0, 1) };
        plot.Bars(["0 (failure)", "1 (success)"], [trial.Probability(0), trial.Probability(1)], color: PlotColor.Blue);
        return plot;
    }

    /// <summary>The variance for every p, with a line at the largest one.</summary>
    public static Plot Variance()
    {
        var plot = new Plot { XLabel = "p", YLabel = "Variance", XLimits = (0, 1), YLimits = (0, 0.3) };
        plot.Function(p => new Bernoulli(p).Variance, 0, 1, color: PlotColor.Blue);
        plot.Segment((0.5, 0), (0.5, 0.25), PlotColor.Rust);
        plot.Text((0.5, 0.275), "0.25", PlotColor.Rust);
        return plot;
    }

    /// <summary>The share of successes after each trial, which settles near p.</summary>
    public static Plot ShareOfSuccesses(double p, int trials)
    {
        int[] outcomes = new Bernoulli(p).Sample(new PhiloxRandom(seed: 1), trials);
        var counts = new double[trials];
        var shares = new double[trials];
        var successes = 0;
        for (var i = 0; i < trials; i++)
        {
            successes += outcomes[i];
            counts[i] = i + 1;
            shares[i] = (double)successes / (i + 1);
        }

        var plot = new Plot { XLabel = "Trials", YLabel = "Share of successes", YLimits = (0, 1) };
        plot.LineAtY(p, label: $"p = {p}", PlotColor.Rust);
        plot.Line(counts, shares, label: "Sample mean", PlotColor.Blue);
        return plot;
    }
}

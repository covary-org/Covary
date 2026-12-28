using Covary.GaussianProcesses;
using Covary.GaussianProcesses.Kernels;
using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Sampling;
using Covary.Plots;

namespace Covary.Lessons;

/// <summary>The pictures of the lesson, so that its own code stays short.</summary>
internal static class GaussianProcessPictures
{
    private static readonly double[] Points = [.. Enumerable.Range(0, 101).Select(i => i / 10.0)];

    /// <summary>The curve that the model expects, in a band that holds the true one about 95% of the time.</summary>
    public static Plot Band(GaussianProcess model, double[] x, double[] y)
    {
        var posterior = model.Fit(x, y);
        var at = Points.Select(point => posterior.Predict(point)).ToArray();

        var plot = new Plot { Title = "Sure near the data, unsure away from it", XLabel = "x", YLabel = "f(x)" };
        plot.FillBetween(
            Points,
            [.. at.Select(prediction => prediction.Mean - 1.96 * prediction.StandardDeviation)],
            [.. at.Select(prediction => prediction.Mean + 1.96 * prediction.StandardDeviation)],
            label: "95% band",
            PlotColor.Blue);
        plot.Line(Points, [.. at.Select(prediction => prediction.Mean)], label: "Best guess", PlotColor.Blue);
        plot.Scatter(x, y, label: "Data", PlotColor.Ink);
        return plot;
    }

    /// <summary>Lines with a random slope and height, before any data.</summary>
    public static Plot LinesBeforeData()
    {
        var plot = NewLinePlot("Random lines, before any data");
        DrawLines(plot, Lines.Prior(Ends));
        return plot;
    }

    /// <summary>Lines that are still likely after three points.</summary>
    public static Plot LinesAfterData()
    {
        var plot = NewLinePlot("Random lines, after three points");
        DrawLines(plot, Lines.Fit(ThreeX, ThreeY).PredictJoint(Ends));
        plot.Scatter(ThreeX, ThreeY, color: PlotColor.Ink);
        return plot;
    }

    /// <summary>What a new observation would be after the three points, with the two predictions of the text.</summary>
    public static Plot PredictionsAfterData()
    {
        var posterior = Lines.Fit(ThreeX, ThreeY);

        // one standard deviation of a new observation, which has the noise in it too
        (double Low, double Mean, double High) At(double x)
        {
            var prediction = posterior.Predict(x);
            var deviation = Math.Sqrt(Math.Pow(prediction.StandardDeviation, 2) + NoiseVariance);
            return (prediction.Mean - deviation, prediction.Mean, prediction.Mean + deviation);
        }

        double[] x = [.. Enumerable.Range(0, 66).Select(i => -3 + i / 10.0)];
        var band = x.Select(At).ToArray();

        var plot = new Plot { XLabel = "x", YLabel = "y" };
        plot.FillBetween(
            x,
            [.. band.Select(at => at.Low)],
            [.. band.Select(at => at.High)],
            label: "One standard deviation",
            PlotColor.Blue);
        plot.Line(x, [.. band.Select(at => at.Mean)], color: PlotColor.Blue);

        plot.Scatter(ThreeX, ThreeY, label: "Data", PlotColor.Ink);

        // on top of the data, because the first is close to a point
        double[] marked = [0.5, 3];
        foreach (var place in marked)
        {
            var (low, _, high) = At(place);
            plot.Line([place, place], [low, high], color: PlotColor.Rust);
        }
        plot.Scatter(marked, [.. marked.Select(place => At(place).Mean)], label: "Predictions", PlotColor.Rust);
        return plot;
    }

    // the three points that the text uses all the way through
    private static readonly double[] ThreeX = [-1, 0.5, 1.5];
    private static readonly double[] ThreeY = [-0.4, 0.9, 1.1];
    private const double NoiseVariance = 0.1;

    // a Gaussian process with this kernel is the linear regression of the text, with a prior on its slope and height
    private static readonly GaussianProcess Lines =
        new(new Linear(slopeVariance: 1, interceptVariance: 1, center: 0), NoiseVariance);

    // two points are enough to draw a line
    private static readonly double[] Ends = [-3, 3];

    // both pictures have the same scale, so that a reader can compare them
    private static Plot NewLinePlot(string title) =>
        new() { Title = title, XLabel = "x", YLabel = "f(x)", YLimits = (-8, 8) };

    private static void DrawLines(Plot plot, MultivariateNormal heights)
    {
        var random = new PhiloxRandom(seed: 3);
        for (var i = 0; i < 12; i++) plot.Line(Ends, [.. heights.Sample(random)], color: PlotColor.Blue);
    }

    /// <summary>Polynomials that all go through the same points, and differ where there are none.</summary>
    public static Plot CurvesThroughTheSamePoints()
    {
        double[] x = [-3, -2.2, -1.5, 1.5, 2.3, 3];
        static double Curve(double x) => 0.9 * x - 0.1 * x * x * x;

        // it is 0 at every point, so adding any amount of it to a curve keeps the curve on the points
        double Extra(double at) => x.Aggregate(1.0, (product, point) => product * (at - point));

        var plot = new Plot { XLabel = "x", YLabel = "f(x)" };
        double[] heights = [-2.5, -1, 0.5, 2];
        foreach (var height in heights)
        {
            // this is the height at x = 0, in the middle of the gap
            plot.Function(at => Curve(at) + height * Extra(at) / Extra(0), -3, 3, color: PlotColor.Blue);
        }
        plot.LineAtX(0, label: "No data here", PlotColor.Rust);
        plot.Scatter([0, 0, 0, 0], heights, label: "Predictions at x = 0", PlotColor.Rust);
        plot.Scatter(x, [.. x.Select(Curve)], label: "Data", PlotColor.Ink);
        return plot;
    }

    /// <summary>A few functions, drawn at random from the model before it sees any data.</summary>
    public static Plot Functions(GaussianProcess model, int count)
    {
        var prior = model.Prior(Points);
        var random = new PhiloxRandom(seed: 3);

        var plot = new Plot { Title = "Functions drawn from a Gaussian process", XLabel = "x", YLabel = "f(x)" };
        for (var i = 0; i < count; i++) plot.Line(Points, [.. prior.Sample(random)]);
        return plot;
    }
}

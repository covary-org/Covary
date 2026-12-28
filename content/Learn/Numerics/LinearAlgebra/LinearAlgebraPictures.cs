using Covary.Plots;

namespace Covary.Lessons;

/// <summary>The diagrams of the lessons on vectors and matrices, so that their own code stays short.</summary>
internal static class LinearAlgebraPictures
{
    // pale versions of the line colours, to go behind numbers
    private static readonly PlotColor PaleBlue = PlotColor.FromHex("#cfdaf8");
    private static readonly PlotColor PaleGreen = PlotColor.FromHex("#bfe3d8");

    // ----- vectors -----

    /// <summary>The vector (4, 3) as an arrow, with how far it goes along each axis.</summary>
    public static Plot OneVector()
    {
        var plot = NewGrid(x: (-0.5, 5.5), y: (-0.5, 3.5));
        plot.Segment((0, 0), (4, 0), PlotColor.Rust, width: 3);
        plot.Segment((4, 0), (4, 3), PlotColor.Green, width: 3);
        plot.Arrow((0, 0), (4, 3), PlotColor.Blue);
        plot.Text((2, -0.25), "4 along", PlotColor.Rust);
        plot.Text((4.6, 1.5), "3 up", PlotColor.Green);
        plot.Text((1.7, 1.75), "v", PlotColor.Blue, size: 20);
        return plot;
    }

    /// <summary>One arrow, then the next from where it ended.</summary>
    public static Plot Adding()
    {
        var plot = NewGrid(x: (-0.5, 7), y: (-0.5, 3.5));
        plot.Arrow((0, 0), (4, 3), PlotColor.Blue);
        plot.Arrow((4, 3), (6, 2), PlotColor.Rust);
        plot.Arrow((0, 0), (6, 2), PlotColor.Green);
        plot.Text((1.7, 1.75), "v", PlotColor.Blue, size: 20);
        plot.Text((5.2, 2.85), "w", PlotColor.Rust, size: 20);
        plot.Text((3.8, 0.8), "v + w", PlotColor.Green, size: 20);
        return plot;
    }

    /// <summary>The same arrow at three lengths, side by side.</summary>
    public static Plot Scaling()
    {
        var plot = new Plot { Axes = false, XLimits = (-0.3, 11.5), YLimits = (-0.9, 3.2) };
        plot.Arrow((0, 0), (4, 3), PlotColor.Blue);
        plot.Arrow((5, 0), (7, 1.5), PlotColor.Rust);
        plot.Arrow((11.2, 3), (7.2, 0), PlotColor.Green);
        plot.Text((2, -0.5), "v", PlotColor.Blue);
        plot.Text((5.8, -0.5), "0.5 v", PlotColor.Rust);
        plot.Text((9.2, -0.5), "-v", PlotColor.Green);
        return plot;
    }

    /// <summary>Two arrows that point the same way, at a right angle, and in opposite ways.</summary>
    public static Plot DotProducts()
    {
        var plot = new Plot { Axes = false, XLimits = (-0.4, 13.4), YLimits = (-1.5, 3.4) };
        Draw(0, (3, 1), (1, 3), "Positive");
        Draw(5.2, (3, 0), (0, 3), "0");
        Draw(11, (2, 1), (-2, 1), "Negative");
        return plot;

        void Draw(double from, (double X, double Y) v, (double X, double Y) w, string sign)
        {
            plot.Arrow((from, 0), (from + v.X, v.Y), PlotColor.Blue);
            plot.Arrow((from, 0), (from + w.X, w.Y), PlotColor.Rust);
            plot.Text((from + (v.X + w.X) / 2, -1), sign);
        }
    }

    // ----- matrices -----

    /// <summary>A 3 by 3 matrix, with its second row, its third column and the entry in both.</summary>
    public static Plot RowAndColumn()
    {
        var plot = new Plot { Axes = false, XLimits = (-2.6, 5.6), YLimits = (-3.3, 1) };
        double[][] values = [[1, 2, 3], [4, 5, 6], [7, 8, 9]];
        DrawMatrix(plot, values, left: 0, (row, column) => (row, column) switch
        {
            (1, 2) => PaleGreen,
            (1, _) => PaleBlue,
            (_, 2) => PlotColor.Apricot,
            _ => null,
        });
        plot.Text((-1.2, -1.5), "Row 2", PlotColor.Blue);
        plot.Text((2.5, 0.5), "Column 3", PlotColor.Rust);
        return plot;
    }

    /// <summary>A row of the first matrix and a column of the second, which give one entry of the product.</summary>
    public static Plot Multiplying()
    {
        var plot = new Plot { Axes = false, XLimits = (-0.3, 11.3), YLimits = (-3.2, 0.2) };
        DrawMatrix(plot, [[1, 2, 3], [4, 5, 6]], left: 0, (row, _) => row == 0 ? PaleBlue : null, top: -0.5);
        plot.Text((3.6, -1.5), "×", size: 20);
        DrawMatrix(plot, [[7, 8], [9, 10], [11, 12]], left: 4.2, (_, column) => column == 0 ? PlotColor.Apricot : null);
        plot.Text((6.8, -1.5), "=", size: 20);
        DrawMatrix(
            plot,
            [[58, 64], [139, 154]],
            left: 7.4,
            (row, column) => (row, column) == (0, 0) ? PaleGreen : null,
            top: -0.5,
            cellWidth: 1.6);
        return plot;
    }

    /// <summary>A square, and where the matrix with the columns (2, 0) and (1, 2) puts it.</summary>
    public static Plot MovingASquare()
    {
        var plot = new Plot { Axes = false, XLimits = (-0.5, 8.6), YLimits = (-0.9, 2.5) };
        plot.Polygon([(0, 0), (1, 0), (1, 1), (0, 1)], fill: PaleGreen);
        plot.Arrow((0, 0), (1, 0), PlotColor.Blue);
        plot.Arrow((0, 0), (0, 1), PlotColor.Rust);
        plot.Text((0.5, -0.5), "Before");

        plot.Arrow((2.2, 0.8), (3.8, 0.8));
        plot.Text((3, 1.2), "M", size: 20);

        plot.Polygon([(5, 0), (7, 0), (8, 2), (6, 2)], fill: PaleGreen);
        plot.Arrow((5, 0), (7, 0), PlotColor.Blue);
        plot.Arrow((5, 0), (6, 2), PlotColor.Rust);
        plot.Text((6, -0.5), "After");
        return plot;
    }

    /// <summary>Squared paper, where one step along is as long as one step up.</summary>
    private static Plot NewGrid((double, double) x, (double, double) y) =>
        new() { EqualScales = true, XLimits = x, YLimits = y };

    /// <summary>Each number in a cell that is 1 high, with a square bracket on both sides.</summary>
    private static void DrawMatrix(
        Plot plot,
        double[][] values,
        double left,
        Func<int, int, PlotColor?> fill,
        double top = 0,
        double cellWidth = 1)
    {
        for (var row = 0; row < values.Length; row++)
        {
            for (var column = 0; column < values[row].Length; column++)
            {
                var corner = (left + column * cellWidth, top - row);
                if (fill(row, column) is { } color) plot.Rectangle(corner, cellWidth, -1, fill: color);
                plot.Text((corner.Item1 + cellWidth / 2, top - row - 0.5), $"{values[row][column]}");
            }
        }

        var right = left + values[0].Length * cellWidth;
        var bottom = top - values.Length;
        foreach (var (side, inwards) in new[] { (left, 0.15), (right, -0.15) })
        {
            plot.Segment((side + inwards, top), (side, top));
            plot.Segment((side, top), (side, bottom));
            plot.Segment((side, bottom), (side + inwards, bottom));
        }
    }
}

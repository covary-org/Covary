using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

// rows and columns
internal static partial class FormulaLayout
{
    /// <summary>A table with its middle on the axis. Its columns are as wide as their widest cells.</summary>
    private static Box SetTable(Table table, Style style)
    {
        const double RuleThickness = 0.04; // 0.4 points, as LaTeX has them

        var format = table.Format;
        Box[][] cells =
            [.. table.Lines.Select(line => line.Cells.Select((cell, i) => SetCell(cell, i, format)).ToArray())];
        var columns = ColumnPlaces(cells, format);

        // down from the top of the table, which is moved to its place at the end
        var parts = new List<(double X, double Y, Box Box)>();
        var (y, depth, gap) = (0.0, 0.0, 0.0);
        for (var i = 0; i < cells.Length; i++)
        {
            var line = table.Lines[i];
            for (var rule = 0; rule < line.RulesAbove; rule++)
            {
                // the first is right below the row before it, and the next one 2 points further down
                y -= depth + gap + (rule == 0 ? RuleThickness : 0.2);
                (depth, gap) = (0, 0);
                parts.Add(SetBar(0, y, columns.Width, RuleThickness, table));
            }

            if (line.Cells.Count == 0) continue; // only the line at the bottom

            var height = Math.Max(format.LeastHeight, cells[i].Max(cell => cell.Height));
            y -= i == 0 ? height : BaselineSkip(depth, height, format) + gap;
            parts.AddRange(cells[i].Select((cell, column) => (columns.PlaceOf(cell, column), y, cell)));

            // LaTeX makes the strut of a row deeper by the gap below it, so a deep cell can use some of it. The lines
            // of amsmath are moved apart instead
            var hasDeepStrut = format.BaselineSkip == 0 && line.Gap > 0;
            depth = Math.Max(format.LeastDepth + (hasDeepStrut ? line.Gap : 0), cells[i].Max(cell => cell.Depth));
            gap = hasDeepStrut ? 0 : line.Gap;
        }

        var size = depth + gap - y;
        foreach (var column in format.RulesBefore)
            parts.Add(SetBar(columns.RulePlace(column) - RuleThickness / 2, -size, RuleThickness, size, table));

        var top = Measure(AxisHeight, style) + size / 2;

        return Box.Combine(columns.Width, [.. parts.Select(part => (part.X, part.Y + top, part.Box))]) with
        {
            Height = top,
            Depth = size - top,
        };
    }

    // baselines are evenly far apart, unless the rows would then come closer than a limit
    private static double BaselineSkip(double depth, double height, TableFormat format)
    {
        const double Rounding = 1e-9; // two struts leave exactly the limit

        return format.BaselineSkip - depth - height >= format.LineSkipLimit - Rounding
            ? format.BaselineSkip
            : depth + height + format.LineSkip;
    }

    private static Box SetCell(IReadOnlyList<Node> cell, int column, TableFormat format)
    {
        // the = of x &= y begins its cell, and an empty atom before it gives it the space of a relation
        IReadOnlyList<Node> row = format.HasEquations && column % 2 == 1 ? [new Group([]), .. cell] : cell;

        return SetRow(row, new Style(format.Level, IsCramped: false));
    }

    private static Columns ColumnPlaces(Box[][] cells, TableFormat format)
    {
        // an array has all the columns that it names, also those that no row uses
        var count = Math.Max(cells.Max(line => line.Length), format.Repeats ? 0 : format.Alignments.Length);
        var widths = new double[count];
        foreach (var line in cells)
        {
            for (var i = 0; i < line.Length; i++) widths[i] = Math.Max(widths[i], line[i].Width);
        }

        var starts = new double[widths.Length];
        var x = format.Margin;
        for (var i = 0; i < widths.Length; i++)
        {
            starts[i] = x;
            x += widths[i] + (i < widths.Length - 1 ? format.GapAfter(i) : format.Margin);
        }

        return new Columns(starts, widths, x, format);
    }

    /// <summary>Where the columns of a table are.</summary>
    private sealed record Columns(double[] Starts, double[] Widths, double Width, TableFormat Format)
    {
        public double PlaceOf(Box cell, int column) => Starts[column] + Format.AlignmentOf(column) switch
        {
            'l' => 0,
            'r' => Widths[column] - cell.Width,
            _ => (Widths[column] - cell.Width) / 2,
        };

        /// <summary>The middle of the gap before a column, or an edge of the table.</summary>
        public double RulePlace(int column) => column == 0 ? 0
            : column == Starts.Length ? Width
            : Starts[column] - Format.GapAfter(column - 1) / 2;
    }
}

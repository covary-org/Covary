using Covary.Numerics;

namespace Covary.Animate.Placing;

/// <summary>
/// Things in rows and columns that line up. A column is as wide as the widest thing in it, and a row as high as the
/// highest. It places them once, and nothing is kept.
/// </summary>
/// <param name="canvas">The one that all of them are on.</param>
/// <param name="cells">The rows from the top, each from left to right and as long as the others.</param>
/// <param name="columnGap">The room between two columns, in units of the scene.</param>
/// <param name="rowGap">The room between two rows, in units of the scene.</param>
internal sealed class Grid(ICanvas canvas, IReadOnlyList<Drawable[]> cells, double columnGap, double rowGap)
{
    /// <summary>
    /// Puts everything in its place around a point.
    /// </summary>
    /// <param name="center">The middle of the whole.</param>
    /// <param name="sideOfColumn">Left, Right, or null for the middle, by the number of the column.</param>
    /// <param name="sideOfRow">Above, Below, or null for the middle, for things of another height than the row.</param>
    public void PlaceAround(Point center, Func<int, Side?> sideOfColumn, Side? sideOfRow)
    {
        Point.CheckFinite(center, nameof(center));
        ValueChecks.CheckNotNegative(columnGap, nameof(columnGap));
        ValueChecks.CheckNotNegative(rowGap, nameof(rowGap));

        Box[][] boxes = [.. cells.Select(row => row.Select(BoxOf).ToArray())];
        if (boxes.Length == 0 || boxes[0].Length == 0) return;
        var columns = boxes[0].Select((_, k) => boxes.Max(row => row[k].Width)).ToArray();
        var rows = boxes.Select(row => row.Max(box => box.Height)).ToArray();
        var (gapX, gapY) = (columnGap / canvas.Unit, rowGap / canvas.Unit);

        var top = center.Y + (rows.Sum() + gapY * (rows.Length - 1)) / 2;
        for (var i = 0; i < rows.Length; i++)
        {
            var left = center.X - (columns.Sum() + gapX * (columns.Length - 1)) / 2;
            for (var k = 0; k < columns.Length; k++)
            {
                var (cell, box) = (new Box(left, top - rows[i], left + columns[k], top), boxes[i][k]);
                Point middle = (
                    sideOfColumn(k) switch
                    {
                        Side.Left => cell.Left + box.Width / 2,
                        Side.Right => cell.Right - box.Width / 2,
                        _ => cell.Center.X,
                    },
                    sideOfRow switch
                    {
                        Side.Above => cell.Top - box.Height / 2,
                        Side.Below => cell.Bottom + box.Height / 2,
                        _ => cell.Center.Y,
                    });

                // the middle of the box can be somewhere else than the Center, as in a group whose members have moved
                cells[i][k].Center += middle - box.Center;
                left += columns[k] + gapX;
            }

            top -= rows[i] + gapY;
        }
    }

    private Box BoxOf(Drawable drawable)
    {
        if (drawable.Canvas != canvas)
        {
            throw new ArgumentException(
                $"The {drawable.Description} is on another canvas. Make the row on the one that made its members");
        }

        drawable.CheckLimits();

        return canvas.Stage.Memory.Answer(
            () => Box.Around([.. drawable.PiecesOnCanvas().SelectMany(piece => piece.Extent)]));
    }
}

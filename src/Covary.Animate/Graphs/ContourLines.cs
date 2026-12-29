using Covary.Plots.Marks;

namespace Covary.Animate.Graphs;

/// <summary>Joins the short pieces of a contour, which come cell by cell, to lines that a pen can follow.</summary>
internal static class ContourLines
{
    /// <summary>
    /// The lines, of which a closed one ends where it began. Two cells that share an edge have exactly the same point
    /// on it, so pieces belong together if their ends are equal.
    /// </summary>
    public static IEnumerable<IReadOnlyList<Point>> Join(IReadOnlyList<ContourPiece> pieces)
    {
        // a line through the very corner of a cell can have a piece of no length there
        (Point From, Point To)[] all =
            [.. pieces.Where(piece => piece.From != piece.To).Select(piece => ((Point)piece.From, (Point)piece.To))];
        var piecesAt = all.Index()
            .SelectMany(it => new[] { (Point: it.Item.From, it.Index), (Point: it.Item.To, it.Index) })
            .ToLookup(it => it.Point, it => it.Index);
        var isUsed = new bool[all.Length];

        // those that end at the edge of the grid first, from there. What is left then has no end
        var starts = piecesAt.Where(ends => ends.Count() == 1).Concat(piecesAt).Select(ends => ends.Key);
        foreach (var start in starts)
        {
            List<Point> line = [start];
            while (TryFindNext(line[^1], out var next)) line.Add(next);
            if (line.Count > 1) yield return line;
        }

        bool TryFindNext(Point point, out Point next)
        {
            next = point;
            foreach (var i in piecesAt[point])
            {
                if (isUsed[i]) continue;
                isUsed[i] = true;
                next = all[i].From == point ? all[i].To : all[i].From;

                return true;
            }

            return false;
        }
    }
}

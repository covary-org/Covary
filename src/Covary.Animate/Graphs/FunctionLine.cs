namespace Covary.Animate.Graphs;

/// <summary>Joins points of a function by straight lines, with a gap wherever it has no height.</summary>
internal static class FunctionLine
{
    // each halves what is left of a step, so 40 find a place as exactly as anybody can see, however close up
    private const int Halvings = 40;

    // what is further off counts as infinite. Near the end of what a double holds, a sum could overflow
    private const double Largest = 1e100;

    /// <summary>
    /// The lines from left to right. There are several if the function gives NaN or infinity somewhere, or has a pole.
    /// </summary>
    /// <param name="f">Takes x, and gives the height.</param>
    /// <param name="ends">The first x and the last.</param>
    /// <param name="edges">The heights where the canvas ends, by which a pole is known. Null if it has none.</param>
    /// <param name="steps">How many straight pieces there are.</param>
    public static IReadOnlyList<IReadOnlyList<Point>> Through(
        Func<double, double> f,
        (double From, double To) ends,
        (double Min, double Max)? edges,
        int steps)
    {
        var lines = new List<List<Point>>();
        var line = new List<Point>();
        var before = PointAt(ends.From);
        Add(before);

        for (var i = 1; i <= steps; i++)
        {
            var after = PointAt(double.Lerp(ends.From, ends.To, (double)i / steps));
            if (HasHeight(before) != HasHeight(after))
            {
                // the end of what can be drawn is somewhere between them, such as 0 for a square root
                var (last, first) = Narrow(before, after, point => HasHeight(point) == HasHeight(before));
                Add(HasHeight(before) ? last : first);
                if (HasHeight(before)) EndLine();
            }
            else if (IsPole(before, after))
            {
                EndLine();
            }

            Add(after);
            before = after;
        }

        EndLine();

        return lines;

        Point PointAt(double x) => (x, f(x));

        void Add(Point point)
        {
            if (HasHeight(point)) line.Add(point);
        }

        void EndLine()
        {
            if (line.Count > 1) lines.Add(line);
            line = [];
        }

        // two points a step apart, one above the upper edge and one below the lower. A line that is only steep passes
        // between the edges somewhere, and a pole never does
        bool IsPole(Point a, Point b)
        {
            if (edges is not var (min, max) || Side(a) * Side(b) != -1) return false;
            var (left, right) = Narrow(a, b, point => Side(point) == Side(a));

            return Side(left) * Side(right) == -1 || !HasHeight(right);

            int Side(Point point) => point.Y > max ? 1 : point.Y < min ? -1 : 0;
        }

        // halves the way between two points again and again, keeping the half where the answer changes
        (Point Left, Point Right) Narrow(Point left, Point right, Func<Point, bool> isLikeLeft)
        {
            for (var k = 0; k < Halvings; k++)
            {
                var middle = PointAt((left.X + right.X) / 2);
                if (isLikeLeft(middle)) left = middle;
                else right = middle;
            }

            return (left, right);
        }
    }

    private static bool HasHeight(Point point) => Math.Abs(point.Y) < Largest;
}

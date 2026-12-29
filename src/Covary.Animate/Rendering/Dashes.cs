using Covary.Animate.Geometry;

namespace Covary.Animate.Rendering;

/// <summary>Cuts a line into dashes, which bend where it does.</summary>
internal static class Dashes
{
    /// <summary>The dashes that can be seen, as lines of their own. The first begins where the line does.</summary>
    /// <param name="line">In pixels, like all that follows.</param>
    /// <param name="dash">The length of a dash, above 0.</param>
    /// <param name="gap">The length of the gap after it.</param>
    /// <param name="seen">
    /// The part of the plane that is seen, with room for the width of the line. A line can go on far beyond the picture
    /// when the camera is close to something, and would have millions of dashes there.
    /// </param>
    public static IReadOnlyList<IReadOnlyList<Point>> Cut(IReadOnlyList<Point> line, double dash, double gap, Box seen)
    {
        var dashes = new List<List<Point>>();
        var period = dash + gap;
        var start = 0.0;

        // whether the last dash has got to the end of the piece before, and goes on round the corner
        var goesOn = false;
        for (var k = 1; k < line.Count; k++)
        {
            var (from, to) = (line[k - 1], line[k]);
            var length = (to - from).Length;
            if (length == 0) continue;

            var end = start + length;
            var (first, last) = Polyline.FindInside(from, to, seen) ?? (0, 0);
            var (enters, leaves) = (start + first * length, start + last * length);

            // each dash is found from its number, as thousands of steps would add up their rounding
            for (var number = Math.Floor(enters / period); number * period < leaves; number++)
            {
                var dashStart = Math.Max(enters, number * period);
                var dashEnd = Math.Min(leaves, number * period + dash);
                if (dashStart >= dashEnd) continue;

                if (!goesOn || dashStart > enters) dashes.Add([PointAt(dashStart)]);
                dashes[^1].Add(PointAt(dashEnd));
                goesOn = false;
            }

            goesOn = dashes.Count > 0 && dashes[^1][^1] == to;
            start = end;

            Point PointAt(double distance) =>
                distance == end ? to : Point.Lerp(from, to, (distance - start) / length);
        }

        return dashes;
    }
}

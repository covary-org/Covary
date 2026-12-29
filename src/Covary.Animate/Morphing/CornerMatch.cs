namespace Covary.Animate.Morphing;

/// <summary>Finds a partner on one closed line for each corner of another, in the same order around both.</summary>
internal static class CornerMatch
{
    /// <summary>
    /// With more corners than this a viewer cannot follow each, and the search grows with the third power of their
    /// number.
    /// </summary>
    public const int MostCorners = 48;

    // what a rotation costs, where 1 is as much as the same way in any other direction. A bar that is turned by 60
    // degrees turns, and one that lay flat and now stands is made less wide and higher
    private const double CostOfRotation = 0.75;

    /// <summary>
    /// The number of the candidate for each point. The points have the shortest way to those, by the sum of the
    /// squares.
    /// </summary>
    /// <param name="points">Around (0, 0), and of about the same size as the candidates.</param>
    /// <param name="candidates">At least as many.</param>
    public static int[] Find(Point[] points, Point[] candidates) =>
        points.Length == candidates.Length ? FindShift(points, candidates) : FindSome(points, candidates);

    /// <summary>If all of them are taken, the only question is where to begin.</summary>
    private static int[] FindShift(Point[] points, Point[] candidates)
    {
        var count = points.Length;
        Point[] twice = [.. candidates, .. candidates];

        // the squares |a - b|^2 = |a|^2 + |b|^2 - 2ab add up to the least where the sum of ab is the largest
        var shift = Enumerable.Range(0, count).MaxBy(start =>
        {
            var fit = RotationFit.Of(points, twice.AsSpan(start, count));

            return Math.Round(double.Lerp(fit.Turned, fit.Plain, CostOfRotation), 9); // the first of equal ones
        });

        return [.. Enumerable.Range(0, count).Select(k => (k + shift) % count)];
    }

    private static int[] FindSome(Point[] points, Point[] candidates)
    {
        var (best, least) = (Array.Empty<int>(), double.PositiveInfinity);
        for (var start = 0; start < candidates.Length; start++)
        {
            var (partners, cost) = FindFrom(start, points, candidates);
            if (cost < least - 1e-9) (best, least) = (partners, cost);
        }

        return best;
    }

    /// <summary>
    /// The partners if the first point has to go to a certain candidate. Each of the rest goes to one that comes after
    /// that of the point before, which dynamic programming finds point by point.
    /// </summary>
    private static (int[] Partners, double Cost) FindFrom(int start, Point[] points, Point[] candidates)
    {
        // least[i, k] is the least cost up to point i if that goes to one of the first k + 1 candidates from the start
        // on, and choice[i, k] is the one that it goes to
        var least = new double[points.Length, candidates.Length];
        var choice = new int[points.Length, candidates.Length];
        for (var i = 0; i < points.Length; i++)
        {
            for (var k = 0; k < candidates.Length; k++)
            {
                var way = points[i] - candidates[(start + k) % candidates.Length];
                var before = (i, k) switch
                {
                    (0, 0) => 0,
                    (0, _) or (_, 0) => double.PositiveInfinity,
                    _ => least[i - 1, k - 1],
                };
                (least[i, k], choice[i, k]) = (before + way.Dot(way), k);
                if (k > 0 && least[i, k - 1] <= least[i, k])
                    (least[i, k], choice[i, k]) = (least[i, k - 1], choice[i, k - 1]);
            }
        }

        var partners = new int[points.Length];
        for (var (i, k) = (points.Length - 1, candidates.Length - 1); i >= 0; i--, k--)
        {
            k = choice[i, k];
            partners[i] = (start + k) % candidates.Length;
        }

        return (partners, least[points.Length - 1, candidates.Length - 1]);
    }
}

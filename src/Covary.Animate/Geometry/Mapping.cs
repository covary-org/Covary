namespace Covary.Animate.Geometry;

/// <summary>
/// Takes points from one set of coordinates to another, as it is at one moment. A <see cref="Similarity"/> is one, and
/// so is what a plane has been through, which can bend a line.
/// </summary>
/// <param name="map">Takes a point to its new place.</param>
/// <param name="scale">How many times longer a unit becomes, for whatever stays round.</param>
/// <param name="longestStep">
/// How far apart the points of a line may be before they are mapped. It is infinite if straight lines stay straight.
/// </param>
internal sealed class Mapping(Func<Point, Point> map, double scale, double longestStep = double.PositiveInfinity)
{
    public static Mapping Identity { get; } = new(point => point, scale: 1);

    public double Scale => scale;

    public double LongestStep => longestStep;

    public Point Map(Point point) => map(point);

    /// <summary>Another one first, and then this.</summary>
    public Mapping After(Mapping first) => new(
        point => map(first.Map(point)),
        scale * first.Scale,
        Math.Min(first.LongestStep, longestStep / first.Scale));

    public static implicit operator Mapping(Similarity similarity) => new(similarity.Map, similarity.Scale);
}

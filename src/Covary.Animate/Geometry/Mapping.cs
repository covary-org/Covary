namespace Covary.Animate.Geometry;

/// <summary>
/// Takes points from one set of coordinates to another, as it is at one moment. A <see cref="Similarity"/> is one, and
/// so is what a plane has been through, which can bend a line.
/// </summary>
/// <param name="map">Takes a point to its new place.</param>
/// <param name="scale">How many times longer a unit becomes, for whatever keeps its shape.</param>
/// <param name="angle">How far it turns whatever keeps its shape. A plane that is only stretched turns nothing.</param>
/// <param name="longestStep">
/// How far apart the points of a line may be before they are mapped. It is infinite if straight lines stay straight.
/// </param>
internal sealed class Mapping(
    Func<Point, Point> map,
    double scale,
    double angle = 0,
    double longestStep = double.PositiveInfinity)
{
    public static Mapping Identity { get; } = new(point => point, scale: 1);

    public double Scale => scale;

    public double Angle => angle;

    public double LongestStep => longestStep;

    /// <summary>Whether shapes keep their shape, so that it is a similarity transformation.</summary>
    public bool IsSimilarity
    {
        get
        {
            if (double.IsFinite(longestStep)) return false;
            var place = Map(Similarity.Identity);

            return map((1, 0)).IsNear(place.Map((1, 0))) && map((0, 1)).IsNear(place.Map((0, 1)));
        }
    }

    public Point Map(Point point) => map(point);

    /// <summary>
    /// The place of something that keeps its shape, such as a word. Only its middle goes where the points there go.
    /// </summary>
    public Similarity Map(Similarity place) =>
        new(map(place.Center), angle + place.Angle, scale * place.Scale);

    /// <summary>The same as a map that can be undone, for one that is known to change no shape.</summary>
    public Similarity ToSimilarity() => new(map((0, 0)), angle, scale);

    /// <summary>Another one first, and then this.</summary>
    public Mapping After(Mapping first) => new(
        point => map(first.Map(point)),
        scale * first.Scale,
        angle + first.Angle,
        Math.Min(first.LongestStep, longestStep / first.Scale));

    public static implicit operator Mapping(Similarity similarity) =>
        new(similarity.Map, similarity.Scale, similarity.Angle);
}

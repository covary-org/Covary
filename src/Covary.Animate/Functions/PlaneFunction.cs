using Covary.Animate.Shapes;
using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>A function that takes every point of a plane somewhere else.</summary>
/// <param name="map">Takes a point to its new place, in the coordinates of the plane.</param>
/// <param name="plane">The plane it is for.</param>
internal sealed class PlaneFunction(Func<Point, Point> map, Plane plane) : IScriptFunction
{
    private Moment _start;
    private IReadOnlyList<Point> _samples = [];

    public string Description { get; } = $"function given to Apply of the {plane.Description}";

    public Point Map(Point point) => plane.Stage.Clock.Ask(this, map, point);

    /// <summary>Says when it is first used, and gives some of the points that it is used for.</summary>
    public void StartAt(Moment start, IReadOnlyList<Point> samples) => (_start, _samples) = (start, samples);

    public bool IsNeededAt(Moment time) =>
        _start <= time && (plane.Followers.Any || plane.Stage.Cast.IsAnythingThere(plane, time));

    public int FindFingerprint()
    {
        var fingerprint = new Fingerprint();
        foreach (var point in _samples) fingerprint.Add(Map(point));

        return fingerprint.Value;
    }
}

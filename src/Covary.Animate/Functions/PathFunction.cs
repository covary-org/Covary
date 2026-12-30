using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>A path that a thing is taken along, from 0 to 1. It can go by other things that move.</summary>
/// <param name="path">Gives the point for a fraction of the way.</param>
/// <param name="thing">What is taken along.</param>
/// <param name="timing">When that happens.</param>
internal sealed class PathFunction(Func<double, Point> path, Drawable thing, Timing timing) : IScriptFunction
{
    // a path that goes round a few times still has several of these on each turn
    private const int Samples = 32;

    public string Description { get; } = $"path given to MoveAlong of the {thing.Description}";

    /// <summary>The point for a fraction of the way, as it is now. Throws if it is not one.</summary>
    public Point At(double fraction)
    {
        var clock = thing.Stage.Clock;
        var point = clock.Ask(this, path, fraction);
        if (!point.IsFinite)
        {
            throw new InvalidOperationException(
                $"The {Description} gives {point} at {fraction}, which is no point of a flat canvas");
        }

        return point;
    }

    // what it gave at the end holds from then on, and is checked with the last step before that
    public bool IsNeededAt(Moment time) => timing.Start <= time && time <= timing.End;

    public int FindFingerprint()
    {
        var fingerprint = new Fingerprint();
        for (var k = 0; k <= Samples; k++) fingerprint.Add(At((double)k / Samples));

        return fingerprint.Value;
    }
}

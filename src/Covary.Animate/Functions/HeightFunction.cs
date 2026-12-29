using Covary.Animate.Graphs;
using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>A function that gives the height above each x, for something on axes or on a plane.</summary>
/// <param name="f">Takes x, and gives the height.</param>
/// <param name="owner">What it is for.</param>
/// <param name="canvas">What that is on.</param>
/// <param name="method">The one that it was given to, for messages.</param>
/// <param name="domain">From where to where it is asked.</param>
internal sealed class HeightFunction(
    Func<double, double> f, Drawable owner, FlatCoordinates canvas, string method, Domain domain) : IScriptFunction
{
    // enough places to see whether it still gives the same
    private const int Samples = 32;

    private Moment _start;

    public string Description => $"function given to {method} of the {owner.Description}";

    /// <summary>The height above x now. It may be NaN.</summary>
    public double At(double x) => owner.Stage.Clock.Ask(this, f, x);

    /// <summary>Has it checked from the moment when it is first used.</summary>
    public void StartAt(Moment start)
    {
        _start = start;
        if (!owner.IsForOnePicture) owner.Stage.Functions.Add(this);
    }

    public bool IsNeededAt(Moment time) =>
        _start <= time && (owner.Followers.Any || owner.Stage.Cast.IsAnythingThere(owner, time));

    public int FindFingerprint()
    {
        var (from, to) = domain.Ends;
        var fingerprint = new Fingerprint();
        for (var k = 0; k <= Samples; k++)
            fingerprint.Add(At(double.Lerp(from, to, (double)k / Samples)) * canvas.UnitOfY);

        return fingerprint.Value;
    }
}

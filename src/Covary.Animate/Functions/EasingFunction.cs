using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>An easing that somebody wrote, for one or several changes that were played together.</summary>
/// <param name="ease">Takes the fraction of the time, and gives that of the change.</param>
/// <param name="name">Of the first change that has it, such as Dot.MoveTo.</param>
/// <param name="start">When the first of them starts.</param>
/// <param name="end">When the last of them ends.</param>
/// <param name="clock">Of the scene.</param>
internal sealed class EasingFunction(Func<double, double> ease, string name, Moment start, Moment end, Clock clock)
    : IScriptFunction
{
    // an easing that goes there and back a few times still has several of these on each way
    private const int Samples = 32;

    public string Description => $"easing of {name}";

    /// <summary>Whether somebody wrote it, and not Covary, whose own always give the same.</summary>
    public static bool IsFromScript(Func<double, double> ease) => ease.Method.DeclaringType != typeof(Easing);

    public double Ease(double fraction) => clock.Ask(this, ease, fraction);

    public bool IsNeededAt(Moment time) => start <= time && time <= end;

    public int FindFingerprint()
    {
        var fingerprint = new Fingerprint();
        for (var k = 0; k <= Samples; k++) fingerprint.Add(Ease((double)k / Samples));

        return fingerprint.Value;
    }
}

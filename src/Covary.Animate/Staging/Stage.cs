using Covary.Animate.Functions;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// What everything of one scene shares: its time, its animations and functions, its theme, its camera, and its cast.
/// It also runs the checks that are due when time passes, and before a picture.
/// </summary>
internal sealed class Stage
{
    // checks that have to wait until nothing before that time can change any more
    private readonly List<(Moment Time, Action Check)> _later = [];

    public Stage(Theme theme, double width, double height)
    {
        Theme = theme;
        Memory = new ShortMemory(Clock);
        Functions = new FunctionCheck(Clock, Memory);
        Animator = new Animator(Clock, Functions);
        Camera = new Camera(this, width, height);
        Cast = new Cast(Clock);
    }

    public Theme Theme { get; }

    public Clock Clock { get; } = new();

    public ShortMemory Memory { get; }

    public FunctionCheck Functions { get; }

    public Animator Animator { get; }

    public Camera Camera { get; }

    /// <summary>Who is on it.</summary>
    public Cast Cast { get; }

    /// <summary>Takes the script on to a time, and checks what has come to its end by then.</summary>
    public void AdvanceTo(Moment time)
    {
        var start = Clock.Reached;
        Clock.AdvanceTo(time);
        if (time > start) Functions.EndStep(start, time);

        var due = _later.Where(it => it.Time <= time).ToArray();
        _later.RemoveAll(it => it.Time <= time);
        foreach (var (_, check) in due) check();
    }

    /// <summary>Checks something once the script has got to a time, or before a picture if that is earlier.</summary>
    public void CheckWhenReached(Moment time, Action check) => _later.Add((time, check));

    /// <summary>Throws if a picture would not be what the script says.</summary>
    public void CheckBeforePicture(Moment time)
    {
        if (Animator.Unplayed is [var forgotten, ..])
        {
            throw new InvalidOperationException(
                $"{forgotten.Name} was made and never played. Hand it to Play or Start. "
                + "Over, After and With give a new one, so play what they give");
        }

        foreach (var (_, check) in _later) check();
        Functions.CheckBeforePicture(time);
    }
}

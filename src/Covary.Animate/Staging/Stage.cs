using Covary.Animate.Functions;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// What everything of one scene shares: its time, its animations and functions, its theme, its camera, and its cast.
/// It also runs the checks that are due when time passes, and before a picture.
/// </summary>
internal sealed class Stage
{
    public Stage(Theme theme, double width, double height)
    {
        Theme = theme;
        Memory = new ShortMemory(Clock);
        Functions = new FunctionCheck(Clock, Memory);
        Animator = new Animator(Clock, Functions);
        Expectations = new Expectations(Clock, Animator);
        Camera = new Camera(this, width, height);
        Cast = new Cast(Clock);
    }

    public Theme Theme { get; }

    public Clock Clock { get; } = new();

    public ShortMemory Memory { get; }

    public FunctionCheck Functions { get; }

    public Animator Animator { get; }

    public Expectations Expectations { get; }

    public Camera Camera { get; }

    /// <summary>Who is on it.</summary>
    public Cast Cast { get; }

    /// <summary>Takes the script on to a time, and checks what has come to its end by then.</summary>
    public void AdvanceTo(Moment time)
    {
        var start = Clock.Reached;
        Clock.AdvanceTo(time);
        if (time > start) Functions.EndStep(start, time);

        Expectations.CheckUntil(time);
    }

    /// <summary>
    /// Throws if something in the script does nothing: an animation that is still waiting to be played, or a property
    /// of something that has turned into another thing.
    /// </summary>
    public void CheckAllIsUsed()
    {
        Cast.CheckNothingIsSetInVain();
        if (Animator.Unplayed is [var forgotten, ..])
        {
            throw new InvalidOperationException(
                $"{forgotten.Name} was made and never played. Hand it to Play or Start. "
                + "Over, After and With give a new one, so play what they give");
        }
    }

    /// <summary>Throws if what is seen at a time would not be what the script says.</summary>
    public void CheckBeforeLooking(Moment time)
    {
        Expectations.CheckAll();
        Functions.CheckBeforePicture(time);
    }
}

using Covary.Animate.Timeline;

namespace Covary.Animate.Scheduling;

/// <summary>
/// Makes and plays the animations of one scene, and remembers those that were made and never played. A script that
/// forgets to play one would otherwise get a film without it, and not a word.
/// </summary>
internal sealed class Animator(Clock clock)
{
    private readonly List<Animation> _unplayed = [];

    /// <summary>In the order they were made. One that went into another is left out, as that stands for it.</summary>
    public IReadOnlyList<Animation> Unplayed => _unplayed;

    /// <summary>An animation of one change, which nobody has played yet.</summary>
    /// <param name="name">For messages, such as Dot.MoveTo.</param>
    /// <param name="change">Makes the change, once it is known when.</param>
    public Animation Make(string name, Action<Timing> change)
    {
        clock.RefuseWhileDrawing(name);

        var animation = new Animation(name, new SingleChange(change), this);
        _unplayed.Add(animation);

        return animation;
    }

    /// <summary>Waits for one animation in place of those it was made from.</summary>
    public void Replace(IEnumerable<Animation> sources, Animation result)
    {
        foreach (var source in sources) _unplayed.Remove(source);
        _unplayed.Add(result);
    }

    /// <summary>
    /// Makes all changes of an animation, which starts at the time reached. Time does not pass: Animation.End says
    /// when it is over.
    /// </summary>
    public void Play(Animation animation)
    {
        clock.RefuseWhileDrawing("Playing an animation");
        if (animation.Animator is { } animator && animator != this)
            throw new InvalidOperationException($"{animation.Name} belongs to another scene");

        var changes = animation.Schedule(clock.Reached);
        _unplayed.Remove(animation);

        // in the order of time, however they were written, as one may look at what those before it have done. A jump
        // goes before a longer change that starts with it
        foreach (var (timing, change) in changes.OrderBy(c => c.Timing.Start).ThenBy(c => c.Timing.End)) change(timing);
    }
}

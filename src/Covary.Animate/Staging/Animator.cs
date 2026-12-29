using Covary.Animate.Functions;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Makes and plays the animations of one scene, and remembers those that were made and never played. A script that
/// forgets to play one would otherwise get a film without it, and not a word.
/// </summary>
internal sealed class Animator(Clock clock, FunctionCheck functions)
{
    private readonly List<Animation> _unplayed = [];
    private readonly List<Action> _afterPlay = [];
    private int _plays;

    /// <summary>In the order they were made. One that went into another is left out, as that stands for it.</summary>
    public IReadOnlyList<Animation> Unplayed => _unplayed;

    /// <summary>An animation of one change, which nobody has played yet.</summary>
    /// <param name="name">For messages, such as Dot.MoveTo.</param>
    /// <param name="change">Makes the change, once it is known when.</param>
    /// <param name="leaving">
    /// What it takes off the scene, if anything. Something in that or on it may be told to go in the same Play, and
    /// this has to know.
    /// </param>
    public Animation Make(string name, Action<Timing> change, IReadOnlyList<Drawable>? leaving = null)
    {
        clock.RefuseWhileDrawing(name);

        var animation = new Animation(name, new SingleChange(name, change, leaving), this);
        _unplayed.Add(animation);

        return animation;
    }

    /// <summary>Waits for one animation in place of those it was made from.</summary>
    public void Replace(IEnumerable<Animation> sources, Animation result)
    {
        clock.RefuseWhileDrawing("Changing an animation");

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

        var changes = animation.Schedule(clock.Reached, new Turn(this, _plays++, Outer: null));
        _unplayed.Remove(animation);
        if (changes.Any(c => c.Timing.End == clock.Reached)) clock.PrepareJump();
        var easings = FindEasings(changes);

        // in the order of time, however they were written, as one may look at what those before it have done. A jump
        // goes before a longer change that starts with it. Then come those that let something go, from the inside
        // outwards, and the others that start together stay as they were written
        _afterPlay.Clear();
        foreach (var (_, timing, change, _) in changes
            .OrderBy(c => c.Timing.Start)
            .ThenBy(c => c.Timing.End > c.Timing.Start)
            .ThenBy(c => c.Leaving is not null)
            .ThenByDescending(c => c.Leaving?.Min(it => it.Surroundings.Carriers.Count())))
        {
            change(easings.TryGetValue(timing.Ease, out var easing) ? timing with { Ease = easing.Ease } : timing);
        }

        foreach (var action in _afterPlay) action();

        foreach (var easing in easings.Values) functions.Add(easing);
    }

    /// <summary>
    /// For a change that needs something of the others in the same Play: runs a check, or the change itself, once all
    /// of them are made, so that the order they are written in makes no difference.
    /// </summary>
    public void AfterPlay(Action action) => _afterPlay.Add(action);

    /// <summary>What an easing gives at 0 and at 1. It cannot change the scene here either.</summary>
    public (double First, double Last) FindEnds(Func<double, double> easing) =>
        clock.At(clock.Now, () => (easing(0), easing(1)));

    /// <summary>The easings that somebody wrote, each once however many changes have it.</summary>
    private Dictionary<Func<double, double>, EasingFunction> FindEasings(IReadOnlyList<TimedChange> changes) => changes
        .Where(change => EasingFunction.IsFromScript(change.Timing.Ease))
        .GroupBy(change => change.Timing.Ease)
        .ToDictionary(same => same.Key, same => new EasingFunction(
            same.Key,
            same.First().Name,
            new Moment(same.Min(change => change.Timing.Start.Microseconds)),
            new Moment(same.Max(change => change.Timing.End.Microseconds)),
            clock));
}

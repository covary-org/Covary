using Covary.Animate.Drawing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// A film as it is being written. Each call adds to it at the time reached so far, and nothing is drawn yet. The middle
/// is (0, 0), and y goes up. Times are in seconds.
/// </summary>
public sealed class Scene : ICanvas
{
    private readonly Stage _stage;

    // later than the time reached if something that was started is still going on
    private Moment _end;

    /// <summary>An empty scene, in Theme.Night if nobody says. Throws unless both sizes are above 0.</summary>
    public Scene(Theme? theme = null, double width = 16, double height = 9)
    {
        ValueChecks.CheckPositive(width, nameof(width));
        ValueChecks.CheckPositive(height, nameof(height));

        _stage = new Stage(theme ?? Theme.Night);
        Width = width;
        Height = height;
    }

    /// <summary>What the colours look like, and how thick lines are if nobody says.</summary>
    public Theme Theme => _stage.Theme;

    /// <summary>How many units fit across the picture.</summary>
    public double Width { get; }

    /// <summary>How many units fit from the bottom of the picture to the top.</summary>
    public double Height { get; }

    /// <summary>How far the script has got or, inside a function that draws, the time of the picture.</summary>
    public double Time => _stage.Clock.Now.Seconds;

    /// <summary>What is on the scene now, from the back to the front.</summary>
    public IReadOnlyList<Drawable> Shown => _stage.Shown;

    Stage ICanvas.Stage => _stage;

    /// <summary>Shows things at once. Throws if one is there already.</summary>
    public void Add(params IEnumerable<Drawable> drawables)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Add));

        foreach (var drawable in CheckOwn(drawables))
            drawable.Presence.Enter((full, _) => full, Timing.Jump(_stage.Clock.Reached));
    }

    /// <summary>Takes things away at once. Throws if one is not there.</summary>
    public void Remove(params IEnumerable<Drawable> drawables)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Remove));

        foreach (var drawable in CheckOwn(drawables))
            drawable.Presence.Leave((full, _) => full, Timing.Jump(_stage.Clock.Reached));
    }

    /// <summary>
    /// Plays animations side by side, and goes on when the longest is over. Throws if one changes something that is not
    /// on the scene or is already changing, or if it has been played before.
    /// </summary>
    public void Play(params IEnumerable<Animation> animations) => WaitFor(Start(Animation.Together(animations)));

    /// <summary>
    /// Starts an animation and goes on with the script at once. Gives it back for WaitFor. Throws where Play does.
    /// </summary>
    public Animation Start(Animation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);

        _stage.Animator.Play(animation);
        ExtendTo(EndOf(animation));

        return animation;
    }

    /// <summary>Lets time pass. What was started goes on, and the rest stands still.</summary>
    public void Wait(double seconds = 1)
    {
        ValueChecks.CheckNotNegative(seconds, nameof(seconds));

        AdvanceTo(Moment.FromSeconds(_stage.Clock.Reached.Seconds + seconds));
    }

    /// <summary>
    /// Waits until a started animation is over. If it already is, no time passes. Throws if it was never started.
    /// </summary>
    public void WaitFor(Animation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);

        AdvanceTo(EndOf(animation));
    }

    /// <summary>
    /// The picture at a time from 0 to the end, with a height in pixels. Throws if an animation was made and never
    /// played, as the picture would be without it.
    /// </summary>
    public Picture PictureAt(double time, int height = 1080)
    {
        if (_stage.Animator.Unplayed is [var forgotten, ..])
        {
            throw new InvalidOperationException(
                $"{forgotten.Name} was made and never played. Hand it to Play or Start. "
                + "Over, After and With give a new one, so play what they give");
        }

        return new Picture(At(time, () => SceneDrawing.Draw(_stage)), this, height);
    }

    /// <summary>
    /// What a function gives at a time of the film, from 0 to the end. For tests, and for measuring:
    /// <c>scene.At(1.5, () => dot.Center)</c>.
    /// </summary>
    public T At<T>(double time, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        ValueChecks.CheckNotNegative(time, nameof(time));
        var moment = Moment.FromSeconds(time);
        if (moment > _end)
            throw new ArgumentOutOfRangeException(nameof(time), time, $"The film ends at {_end}");

        return _stage.Clock.At(moment, read);
    }

    private void AdvanceTo(Moment time)
    {
        _stage.Clock.AdvanceTo(time);
        ExtendTo(time);
    }

    private void ExtendTo(Moment time)
    {
        if (time > _end) _end = time;
    }

    private static Moment EndOf(Animation animation) => animation.End ?? throw new InvalidOperationException(
        $"{animation.Name} was never started. Wait for what Start gives back, as Over, After and With make a new one");

    private Drawable[] CheckOwn(IEnumerable<Drawable> drawables)
    {
        ArgumentNullException.ThrowIfNull(drawables);
        Drawable[] all = [.. drawables];
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i] is null) throw new ArgumentException($"drawables[{i}] is null", nameof(drawables));
            if (all[i].Stage != _stage)
                throw new ArgumentException($"{all[i].Description} belongs to another scene", nameof(drawables));
        }

        return all;
    }
}

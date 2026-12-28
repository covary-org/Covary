namespace Covary.Animate.Timeline;

/// <summary>
/// What "now" means in one film: the time that the script has reached or, inside a function that draws, the time of the
/// picture.
/// </summary>
internal sealed class Clock
{
    // pictures are drawn side by side, so each thread has a time of its own
    private readonly ThreadLocal<Run?> _run = new();

    /// <summary>How far the script has got.</summary>
    public Moment Reached { get; private set; }

    /// <summary>How often the script has set something at once so far.</summary>
    public int Jumps { get; private set; }

    /// <summary>How many changes the script has made so far. As long as it is the same, so is the film.</summary>
    public int Changes { get; private set; }

    public Moment Now => Run?.Time ?? Reached;

    /// <summary>The function that draws in which this is asked, or null in the script itself.</summary>
    public Run? Run => _run.Value;

    /// <summary>Whether this is asked inside a function that draws.</summary>
    public bool IsDrawing => Run is not null;

    /// <summary>Whether this is asked inside <see cref="Hold"/>.</summary>
    public bool IsHolding => Run is { Holds: true };

    /// <summary>Takes the script on to a time. It never goes back, so one that has passed changes nothing.</summary>
    public void AdvanceTo(Moment time)
    {
        RefuseWhileDrawing("Letting time pass");

        if (time > Reached) Reached = time;
    }

    /// <summary>Something has just been set, so what was read at this moment may not be true any more.</summary>
    public void NoteJump() => Jumps++;

    /// <summary>A property has just been told to change, now or later.</summary>
    public void NoteChange() => Changes++;

    /// <summary>What a function gives when now is another time.</summary>
    public T At<T>(Moment time, Func<T> read) => Execute(time, function: null, IsHolding, static read => read(), read);

    /// <summary>
    /// The same for a change that is made now and starts at that time. It goes by what it reads here, so none of those
    /// properties can be told to change before then any more.
    /// </summary>
    public T Hold<T>(Moment time, Func<T> read) =>
        Execute(time, function: null, holds: true, static read => read(), read);

    /// <summary>Reads something inside Hold and leaves it free to change, for somebody who checks it later.</summary>
    public T LetGo<T>(Func<T> read) => Execute(Now, function: null, holds: false, static read => read(), read);

    /// <summary>
    /// What a function of the script gives now. In it nothing on the scene can be changed. Throws if it is running
    /// already, which means that it needs its own answer.
    /// </summary>
    public TOut Ask<TIn, TOut>(IScriptFunction function, Func<TIn, TOut> f, TIn x)
    {
        Run?.CheckIsNotIn(function);

        return Execute(Now, function, IsHolding, f, x);
    }

    /// <summary>Throws inside a function that draws, as that can be called in any order and more than once.</summary>
    /// <param name="what">What was tried, to start the message with.</param>
    public void RefuseWhileDrawing(string what)
    {
        if (IsDrawing)
        {
            throw new InvalidOperationException(
                $"{what} is not possible here. A function that draws can only make things and read values, and one "
                + "given to Change can only set properties of the thing that it changes");
        }
    }

    private TOut Execute<TIn, TOut>(Moment time, IScriptFunction? function, bool holds, Func<TIn, TOut> f, TIn x)
    {
        // a function that draws can ask for yet another time, and then goes on with its own
        var outer = Run;
        _run.Value = new Run(time, function, outer, holds);
        try
        {
            return f(x);
        }
        finally
        {
            _run.Value = outer;
        }
    }
}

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

    /// <summary>
    /// Runs before anything is set at once, as what has been read at this moment may not be true after that.
    /// </summary>
    public Action? BeforeJump { get; set; }

    /// <summary>The script is about to set something at the time that it has reached.</summary>
    public void PrepareJump() => BeforeJump?.Invoke();

    /// <summary>A property has just been told to change, now or later.</summary>
    public void NoteChange() => Changes++;

    /// <summary>What a function gives when now is another time.</summary>
    public T At<T>(Moment time, Func<T> read) =>
        Execute(new Run(time, function: null, Run, Run?.Change, IsHolding), static read => read(), read);

    /// <summary>
    /// What a function gives at the start of a change, which is worked out from what is read here. So none of those
    /// properties can be told to change before that any more.
    /// </summary>
    public T Hold<T>(Timing change, Func<T> read) =>
        Execute(new Run(change.Start, function: null, Run, change, holds: true), static read => read(), read);

    /// <summary>Runs the function that says what a change sets, which goes into the draft.</summary>
    public void Write(Draft draft, Timing change, Action set) => Execute(
        new Run(change.Start, function: null, Run, change, holds: true, draft),
        static it => { it.draft.Write(it.set); return true; },
        (draft, set));

    /// <summary>Reads something inside Hold and leaves it free to change, for somebody who checks it later.</summary>
    public T LetGo<T>(Func<T> read) =>
        Execute(new Run(Now, function: null, Run, Run?.Change, holds: false), static read => read(), read);

    /// <summary>
    /// What a function of the script gives now. In it nothing on the scene can be changed. Throws if it is running
    /// already, which means that it needs its own answer. What it sets on the thing that it was given, if it was given
    /// any, goes into the draft.
    /// </summary>
    public TOut Ask<TIn, TOut>(IScriptFunction function, Func<TIn, TOut> f, TIn x, Draft? draft = null)
    {
        Run?.CheckIsNotIn(function);

        return Execute(new Run(Now, function, Run, Run?.Change, IsHolding, draft), f, x);
    }

    /// <summary>Throws inside a function that draws, as that can be called in any order and more than once.</summary>
    /// <param name="what">What was tried, to start the message with.</param>
    public void RefuseWhileDrawing(string what)
    {
        if (IsDrawing)
        {
            throw new InvalidOperationException(
                $"{what} is not possible here. A function that draws can only read values, make things and set what it "
                + "has made. One given to Change or Bind can also set the thing that it was given");
        }
    }

    private TOut Execute<TIn, TOut>(Run run, Func<TIn, TOut> f, TIn x)
    {
        // a function that draws can ask for yet another time, and then goes on with its own
        var outer = Run;
        _run.Value = run;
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

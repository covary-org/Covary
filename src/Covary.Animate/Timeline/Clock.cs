namespace Covary.Animate.Timeline;

/// <summary>
/// What "now" means in one film: the time that the script has reached or, inside a function that draws, the time of the
/// picture.
/// </summary>
internal sealed class Clock
{
    // pictures are drawn side by side, so each thread has a time of its own
    private readonly ThreadLocal<Moment?> _picture = new();

    /// <summary>How far the script has got.</summary>
    public Moment Reached { get; private set; }

    public Moment Now => _picture.Value ?? Reached;

    /// <summary>Whether this is asked inside a function that draws.</summary>
    public bool IsDrawing => _picture.Value is not null;

    /// <summary>Takes the script on to a time. It never goes back, so one that has passed changes nothing.</summary>
    public void AdvanceTo(Moment time)
    {
        RefuseWhileDrawing("Letting time pass");

        if (time > Reached) Reached = time;
    }

    /// <summary>What a function gives when now is another time.</summary>
    public T At<T>(Moment time, Func<T> read)
    {
        // a function that draws can ask for yet another time, and then goes on with its own
        var outer = _picture.Value;
        _picture.Value = time;
        try
        {
            return read();
        }
        finally
        {
            _picture.Value = outer;
        }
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
}

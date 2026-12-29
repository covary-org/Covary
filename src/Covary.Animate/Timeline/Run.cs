namespace Covary.Animate.Timeline;

/// <summary>
/// One call of a function that draws, or one look at another time, and the run that it was made in. What is made in a
/// run belongs to it, and is gone afterwards.
/// </summary>
/// <param name="time">When now is in it.</param>
/// <param name="function">What is asked. Null for a look at another time.</param>
/// <param name="outer">The run that it was made in, if any.</param>
/// <param name="change">The change that is being worked out in it, if any.</param>
/// <param name="holds">Whether a property that is read in it cannot be told to change before that any more.</param>
/// <param name="draft">What it sets on the thing that it was given, or null if it was given none.</param>
internal sealed class Run(
    Moment time,
    IScriptFunction? function,
    Run? outer,
    Timing? change,
    bool holds,
    Draft? draft = null)
{
    public Moment Time => time;

    public Timing? Change => change;

    public bool Holds => holds;

    /// <summary>The function that is waiting for this, from the inside. Null if there is none.</summary>
    public IScriptFunction? Asking => function ?? outer?.Asking;

    /// <summary>
    /// What is set in it goes in here. A look at another time is a part of the run that it was made in, and another
    /// function is not.
    /// </summary>
    public Draft? Draft => draft ?? (function is null ? outer?.Draft : null);

    /// <summary>Whether anybody has asked in it what is on the scene.</summary>
    public bool HasReadShown { get; private set; }

    private IScriptFunction? Function => function;

    private Run? Outer => outer;

    private Draft? OwnDraft => draft;

    /// <summary>Whether a run is another one, or was made somewhere in it. Everything is within the script.</summary>
    public static bool IsWithin(Run? run, Run? other)
    {
        while (run != other && run is not null) run = run.Outer;

        return run == other;
    }

    /// <summary>
    /// What is being set at this moment on the thing that has these properties, also by a function that is waiting for
    /// this one. Null if nothing is.
    /// </summary>
    public Draft? FindDraft(Properties? owner)
    {
        var run = this;
        while (run is not null && (run.OwnDraft is null || run.OwnDraft.Owner != owner || run.Time != time))
            run = run.Outer;

        return run?.OwnDraft;
    }

    public void NoteThatShownIsRead()
    {
        for (var run = this; run is not null; run = run.Outer) run.HasReadShown = true;
    }

    /// <summary>Throws if a function is running already, as it would call itself for ever.</summary>
    public void CheckIsNotIn(IScriptFunction again)
    {
        var run = this;
        while (run is not null && run.Function != again) run = run.Outer;
        if (run is null) return;

        var between = new List<string>();
        for (var inner = this; inner != run; inner = inner!.Outer)
        {
            if (inner!.Function is { } other) between.Insert(0, $"the {other.Description}");
        }

        throw NeedsItself(again, between);
    }

    /// <summary>For a function that cannot be answered before it has given its answer.</summary>
    /// <param name="function">The one that is asked twice.</param>
    /// <param name="between">Those that it needs, and that need it.</param>
    public static InvalidOperationException NeedsItself(IScriptFunction function, IReadOnlyList<string> between)
    {
        var way = between.Count > 0 ? $", by way of {string.Join(" and ", between)}" : "";

        return new InvalidOperationException(
            $"The {function.Description} needs its own answer{way}. Work it out from a Number, or from things that do "
            + "not go by it");
    }
}

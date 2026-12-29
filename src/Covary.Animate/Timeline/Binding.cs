namespace Covary.Animate.Timeline;

/// <summary>
/// A function that says what some properties of a thing are, from the moment when it was bound until that ends. It is
/// asked again for each picture, and only once for all that it sets.
/// </summary>
/// <param name="function">The function as the rest of the scene knows it.</param>
/// <param name="set">Sets the properties.</param>
/// <param name="first">What it has set when it was bound. It has to set the same ones each time.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="memory">Keeps the values for as long as a picture is worked out.</param>
internal sealed class Binding(IScriptFunction function, Action set, Draft first, Clock clock, ShortMemory memory)
{
    public Moment Start { get; } = clock.Now;

    /// <summary>Null as long as it goes on.</summary>
    public Moment? End { get; set; }

    public bool IsBoundAt(Moment time) => Start <= time && (End is not { } end || time < end);

    /// <summary>Whether it sets a property, or something that is made up of several.</summary>
    public bool Sets(object key) => first.Has(key);

    /// <summary>What it gives for one of the properties that it sets.</summary>
    public T Find<T>(Track<T> property, Moment time) =>
        (time == clock.Now ? Values : clock.At(time, () => Values)).Get(property);

    /// <summary>All that it sets, as it is now.</summary>
    public Draft Values => memory.Once(this, nameof(Values), () =>
    {
        var draft = new Draft(first.Owner, change: null, this);
        try
        {
            // what is worked out while only a part of the values is known has to be forgotten
            return clock.Ask(function, it => memory.Assume(it, () => { it.Write(set); return it; }), draft, draft);
        }
        catch (ArgumentException error)
        {
            throw new InvalidOperationException(
                $"The {function.Description} cannot set this at {clock.Now}. {error.Message}", error);
        }
    });

    /// <summary>
    /// For a value of a draft that is read while the function is still running. Whatever is worked out from it is
    /// forgotten afterwards. Throws if another function reads it, as its answer would rest on half of this one.
    /// </summary>
    public void NoteReadOf(Draft draft)
    {
        if (clock.Run!.Asking != function) clock.Run.CheckIsNotIn(function);
        memory.NoteUse(draft);
    }

    /// <summary>Throws if a run of the function has not set the same properties as the first.</summary>
    public void CheckIsComplete(Draft draft)
    {
        var missing = first.Keys.FirstOrDefault(key => !draft.Has(key));
        var added = draft.Keys.FirstOrDefault(key => !first.Has(key));
        if ((missing ?? added) is not { } other) return;

        var name = other is IProperty property ? property.Name : other;
        throw new InvalidOperationException(
            $"The {function.Description} {(missing is null ? "sets" : "does not set")} {name} at {clock.Now}, unlike "
            + "when it was bound. It has to set the same properties each time");
    }

    public InvalidOperationException NeedsItself() => Run.NeedsItself(function, between: []);
}

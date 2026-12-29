namespace Covary.Animate.Timeline;

/// <summary>All properties of one thing, so that several can be changed together.</summary>
/// <param name="owner">For messages, such as Dot.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="memory">Has what has been worked out from them.</param>
/// <param name="noteSet">Hears the name of each one that the script sets at once, or binds.</param>
internal sealed class Properties(string owner, Clock clock, ShortMemory memory, Action<string>? noteSet = null)
{
    private readonly List<IProperty> _tracks = [];

    // the functions that say now what some of them are
    private readonly List<Binding> _bindings = [];

    /// <summary>For messages, such as Dot.</summary>
    public string Owner => owner;

    /// <summary>
    /// What is being set on the thing, if a function is running that was given it. Null at any other time.
    /// </summary>
    public Draft? Draft => clock.Run?.Draft is { } draft && draft.Owner == this ? draft : null;

    /// <summary>Whether a function says now what some of them are.</summary>
    public bool AnyBound => _bindings.Count > 0;

    /// <summary>To be called when the script has set one of them at once, or bound it.</summary>
    public void NoteSet(string name) => noteSet?.Invoke(name);

    /// <summary>A new property. Throws if its first value is not allowed.</summary>
    public Track<T> Add<T>(string name, T initial, Func<T, T, double, T> mix, Action<T, string>? check = null)
    {
        var fullName = $"{owner}.{name}";
        check?.Invoke(initial, fullName);

        var track = new Track<T>(fullName, initial, clock, memory, mix, check, this);
        _tracks.Add(track);

        return track;
    }

    /// <summary>A new property that has nothing between two values, so that it changes at once.</summary>
    public Track<T> AddSwitch<T>(string name, T initial) => Add(name, initial, (from, to, t) => t > 0 ? to : from);

    /// <summary>
    /// Changes over time whatever a function sets. The function runs once, as if it were the start of the change, and
    /// each property it has set reads as the new value from then on.
    /// </summary>
    public void Change(Action set, Timing timing)
    {
        var draft = Write(set, timing, nameof(Change));
        foreach (var track in _tracks) track.ChangeTo(draft, timing);
    }

    /// <summary>
    /// Lets a function say from now on what the properties are that it sets. It runs once as if it changed them at
    /// once, to see which those are.
    /// </summary>
    public Binding Bind(IScriptFunction function, Action set)
    {
        clock.PrepareJump();
        var first = Write(set, Timing.Jump(clock.Now), nameof(Bind));

        var binding = new Binding(function, set, first, clock, memory);
        foreach (var track in _tracks) track.Bind(binding);
        _bindings.Add(binding);

        return binding;
    }

    /// <summary>Ends all bindings. Each property stays as it is now. Throws if there is none.</summary>
    public void Unbind()
    {
        if (_bindings.Count == 0)
            throw new InvalidOperationException($"Nothing of this {owner} is bound, so there is nothing to unbind");

        // all are read first, as one can go by another
        (Binding Binding, Draft Last)[] ending = [.. _bindings.Select(binding => (binding, binding.Values))];
        foreach (var (binding, last) in ending)
        {
            foreach (var track in _tracks) track.Unbind(binding, last);
            binding.End = clock.Now;
        }

        _bindings.Clear();
    }

    /// <summary>
    /// For something that is made up of several properties, such as the end of a line. A function that is bound may set
    /// only a part of those, or has not come to all of them yet, and then they are as if it were not bound. At any
    /// other time this only reads.
    /// </summary>
    /// <param name="read">Reads the properties.</param>
    /// <param name="name">What they make up. Throws if the function sets that, and has not done so yet.</param>
    public T BeforeBinding<T>(Func<T> read, string? name = null)
    {
        if (Draft is not { Binding: { } binding } draft) return read();
        if (name is not null && binding.Sets(name) && !draft.Has(name)) throw binding.NeedsItself();

        return draft.BeforeBinding(read);
    }

    private Draft Write(Action set, Timing timing, string what)
    {
        var draft = new Draft(this, timing);
        clock.Write(draft, timing, set);
        if (draft.Keys.Count == 0)
            throw new InvalidOperationException($"The function given to {owner}.{what} sets no property of it");

        return draft;
    }
}

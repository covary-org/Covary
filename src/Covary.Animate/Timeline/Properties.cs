namespace Covary.Animate.Timeline;

/// <summary>All properties of one thing, so that several can be changed together.</summary>
/// <param name="owner">For messages, such as Dot.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="memory">Has what has been worked out from them.</param>
internal sealed class Properties(string owner, Clock clock, ShortMemory memory)
{
    private readonly List<IDraftable> _tracks = [];
    private readonly List<Action> _onceSet = [];

    /// <summary>
    /// The time of the change whose function is running, for a property that needs others to stand still in it. Null
    /// at any other time.
    /// </summary>
    public Timing? Changing { get; private set; }

    /// <summary>A new property. Throws if its first value is not allowed.</summary>
    public Track<T> Add<T>(string name, T initial, Func<T, T, double, T> mix, Action<T, string>? check = null)
    {
        var fullName = $"{owner}.{name}";
        check?.Invoke(initial, fullName);

        var track = new Track<T>(fullName, initial, clock, memory, mix, check);
        _tracks.Add(track);

        return track;
    }

    /// <summary>The same for one that has nothing between two values, so that it changes at once.</summary>
    public Track<T> AddSwitch<T>(string name, T initial) => Add(name, initial, (from, to, t) => t > 0 ? to : from);

    /// <summary>
    /// For a property that goes by others, while the function of a change is running: does something once that has set
    /// all that it sets, and each property still reads as its new value.
    /// </summary>
    public void OnceSet(Action action) => _onceSet.Add(action);

    /// <summary>
    /// Changes over time whatever a function sets. The function runs once, as if it were the start of the change, and
    /// each property it has set reads as the new value from then on.
    /// </summary>
    public void Change(Action set, Timing timing)
    {
        Action<Timing>[] changes;
        foreach (var track in _tracks) track.StartDraft();
        Changing = timing;
        try
        {
            clock.Hold(timing, () =>
            {
                set();
                foreach (var action in _onceSet) action();

                return true;
            });
        }
        finally
        {
            Changing = null;
            _onceSet.Clear();
            changes = [.. _tracks.Select(track => track.EndDraft()).OfType<Action<Timing>>()];
        }

        if (changes.Length == 0)
            throw new InvalidOperationException($"The function given to {owner}.Change sets no property of it");
        foreach (var change in changes) change(timing);
    }
}

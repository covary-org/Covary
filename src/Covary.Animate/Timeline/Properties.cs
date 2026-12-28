namespace Covary.Animate.Timeline;

/// <summary>All properties of one thing, so that several can be changed together.</summary>
/// <param name="owner">For messages, such as Dot.</param>
/// <param name="clock">Says when now is.</param>
internal sealed class Properties(string owner, Clock clock)
{
    private readonly List<IDraftable> _tracks = [];

    /// <summary>A new property. Throws if its first value is not allowed.</summary>
    public Track<T> Add<T>(string name, T initial, Func<T, T, double, T> mix, Action<T, string>? check = null)
    {
        var fullName = $"{owner}.{name}";
        check?.Invoke(initial, fullName);

        var track = new Track<T>(fullName, initial, clock, mix, check);
        _tracks.Add(track);

        return track;
    }

    /// <summary>
    /// Changes over time whatever a function sets. The function runs once, as if it were the start of the change, and
    /// each property it has set reads as the new value from then on.
    /// </summary>
    public void Change(Action set, Timing timing)
    {
        Action<Timing>[] changes;
        foreach (var track in _tracks) track.StartDraft();
        try
        {
            clock.At(timing.Start, () => { set(); return true; });
        }
        finally
        {
            changes = [.. _tracks.Select(track => track.EndDraft()).OfType<Action<Timing>>()];
        }

        if (changes.Length == 0)
            throw new InvalidOperationException($"The function given to {owner}.Change sets no property of it");
        foreach (var change in changes) change(timing);
    }
}

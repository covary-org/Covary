namespace Covary.Animate.Timeline;

/// <summary>
/// What a function has set on the thing that it was given, while it runs. Nothing on the scene has changed by that, and
/// only the function sees the new values.
/// </summary>
/// <param name="owner">All properties of that thing.</param>
/// <param name="change">The change that the function is for, or null if it is bound.</param>
/// <param name="binding">What the function is bound to, or null if it is for a change.</param>
internal sealed class Draft(Properties owner, Timing? change, Binding? binding = null)
{
    // by the property, or by a name for what is made up of several
    private readonly Dictionary<object, object?> _values = [];
    private readonly List<Action> _onceSet = [];

    public Properties Owner => owner;

    public Timing? Change => change;

    public Binding? Binding => binding;

    /// <summary>Whether a property that is not set yet reads as it was before the function was bound.</summary>
    public bool ReadsBeforeBinding { get; private set; }

    /// <summary>What has been set.</summary>
    public IReadOnlyCollection<object> Keys => _values.Keys;

    public IEnumerable<object?> Values => _values.Values;

    public void Set<T>(Track<T> property, T value) => _values[property] = value;

    /// <summary>
    /// Notes that something has been set that is made up of several properties, such as an end of a line.
    /// </summary>
    public void Note(string name) => _values[name] = null;

    public bool Has(object key) => _values.ContainsKey(key);

    /// <summary>What a property has been set to. It has to have been set.</summary>
    public T Get<T>(Track<T> property) => (T)_values[property]!;

    /// <summary>
    /// For a property that goes by others: does something once the function has set all that it sets, and each of them
    /// still reads as its new value.
    /// </summary>
    public void OnceSet(Action action) => _onceSet.Add(action);

    /// <summary>Runs the function and what has to wait for it.</summary>
    public void Write(Action set)
    {
        set();
        binding?.CheckIsComplete(this);
        foreach (var action in _onceSet) action();
    }

    /// <summary>
    /// Reads something that goes by properties which the function has not set yet, or sets only as a part of this. They
    /// are as they were before it was bound, which only a function that is bound can ask for.
    /// </summary>
    public T BeforeBinding<T>(Func<T> read)
    {
        var before = ReadsBeforeBinding;
        ReadsBeforeBinding = true;
        try
        {
            return read();
        }
        finally
        {
            ReadsBeforeBinding = before;
        }
    }
}

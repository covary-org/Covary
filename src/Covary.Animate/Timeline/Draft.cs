using System.Diagnostics.CodeAnalysis;

namespace Covary.Animate.Timeline;

/// <summary>
/// What a function has set on the thing that it was given, while it runs. Nothing on the scene has changed by that, and
/// only the function sees the new values.
/// </summary>
/// <param name="owner">All properties of that thing.</param>
/// <param name="change">The change that the function is for.</param>
internal sealed class Draft(Properties owner, Timing change)
{
    private readonly Dictionary<IProperty, object?> _values = [];
    private readonly List<Action> _onceSet = [];

    public Properties Owner => owner;

    public Timing Change => change;

    public bool IsEmpty => _values.Count == 0;

    public void Set<T>(Track<T> property, T value) => _values[property] = value;

    /// <summary>Whether a property has been set, and to what.</summary>
    public bool TryGet<T>(Track<T> property, [MaybeNullWhen(false)] out T value)
    {
        var isSet = _values.TryGetValue(property, out var it);
        value = isSet ? (T)it! : default;

        return isSet;
    }

    /// <summary>
    /// For a property that goes by others: does something once the function has set all that it sets, and each of them
    /// still reads as its new value.
    /// </summary>
    public void OnceSet(Action action) => _onceSet.Add(action);

    /// <summary>Runs the function and what has to wait for it.</summary>
    public void Write(Action set)
    {
        set();
        foreach (var action in _onceSet) action();
    }
}

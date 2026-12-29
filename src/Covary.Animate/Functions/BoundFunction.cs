using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>A function given to Bind, which sets some properties of a thing again for each picture.</summary>
internal sealed class BoundFunction : IScriptFunction
{
    private readonly Stage _stage;
    private readonly Func<Moment, bool> _isSeenAt;
    private readonly Binding _binding;

    /// <summary>Asks it from now on.</summary>
    /// <param name="stage">The one that the thing is on.</param>
    /// <param name="properties">Of the thing.</param>
    /// <param name="name">Of the thing, for messages. Later on it would go by the function itself.</param>
    /// <param name="isSeenAt">Whether a picture at a time depends on the thing.</param>
    /// <param name="set">The function.</param>
    public BoundFunction(
        Stage stage,
        Properties properties,
        string name,
        Func<Moment, bool> isSeenAt,
        Action set)
    {
        Description = $"function given to Bind of the {name}";
        _stage = stage;
        _isSeenAt = isSeenAt;
        _binding = properties.Bind(this, set);
        stage.Functions.Add(this);
    }

    public string Description { get; }

    public bool IsNeededAt(Moment time) => _binding.IsBoundAt(time) && _isSeenAt(time);

    public int FindFingerprint()
    {
        var fingerprint = new Fingerprint();
        foreach (var value in _binding.Values.Values) fingerprint.Add(value, _stage.Theme);

        return fingerprint.Value;
    }
}

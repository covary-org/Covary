using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// A number that can change during the film, for others to be worked out from. The script reads its value now, and a
/// function that draws reads its value at the time of the picture.
/// </summary>
/// <remarks>
/// It works wherever a double does, as in <c>x * x</c> or <c>$"{x:F2}"</c>. A variable of the type double or
/// <c>x.Value</c> keeps the value of that moment, while <c>var y = x</c> is the same Number under another name.
/// </remarks>
#pragma warning disable CS0660, CS0661 // == is only there to be refused, so Equals has nothing to agree with
public sealed class Number : IFormattable
#pragma warning restore CS0660, CS0661
{
    private const string HowToCompare =
        "Two Numbers cannot be compared like this. Write a.Value == b.Value, or a is null";

    private readonly Stage _stage;
    private readonly Track<double> _value;

    internal Number(Stage stage, double value)
    {
        _stage = stage;
        _value = new Properties(nameof(Number), stage.Clock, stage.Memory)
            .Add(nameof(Value), value, double.Lerp, ValueChecks.CheckFinite);
    }

    /// <summary>Setting it jumps there at once. Throws unless it is finite.</summary>
    public double Value { get => _value.Now; set => _value.Now = value; }

    public static implicit operator double(Number number)
    {
        ArgumentNullException.ThrowIfNull(number);

        return number.Value;
    }

    /// <summary>Does not compile. Write <c>a.Value == b.Value</c>, or <c>a is null</c>.</summary>
    [Obsolete(HowToCompare, error: true)]
    public static bool operator ==(Number? a, Number? b) => throw new NotSupportedException(HowToCompare);

    /// <summary>Does not compile. Write <c>a.Value != b.Value</c>, or <c>a is not null</c>.</summary>
    [Obsolete(HowToCompare, error: true)]
    public static bool operator !=(Number? a, Number? b) => throw new NotSupportedException(HowToCompare);

    /// <summary>
    /// Goes to a value through every value in between. Throws in Play if it is on its way to another one then.
    /// </summary>
    public Animation To(double value)
    {
        ValueChecks.CheckFinite(value, nameof(value));

        return _stage.Animator.Make($"{nameof(Number)}.{nameof(To)}", timing => _value.ChangeTo(value, timing));
    }

    /// <summary>Its value now, written as a double is.</summary>
    public override string ToString() => ToString(format: null, provider: null);

    /// <inheritdoc cref="ToString()"/>
    public string ToString(string? format, IFormatProvider? provider) => Value.ToString(format, provider);
}

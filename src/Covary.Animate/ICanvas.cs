using Covary.Animate.Staging;

namespace Covary.Animate;

/// <summary>
/// Somewhere with coordinates that things can be put on, such as a <see cref="Scene"/>. The methods in
/// <see cref="Shapes"/> make them. Only Covary can make a new kind of canvas.
/// </summary>
public interface ICanvas
{
    internal Stage Stage { get; }
}

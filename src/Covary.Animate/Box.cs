namespace Covary.Animate;

/// <summary>The smallest upright rectangle around something, by the places of its four sides.</summary>
public readonly record struct Box(double Left, double Bottom, double Right, double Top)
{
    /// <summary>The point in the middle.</summary>
    public Point Center => new((Left + Right) / 2, (Bottom + Top) / 2);

    public double Width => Right - Left;

    public double Height => Top - Bottom;
}

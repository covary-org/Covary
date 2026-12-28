using Covary.Numerics;

namespace Covary.Animate.Following;

/// <summary>The box around a thing, with some room on each side.</summary>
internal sealed class Frame : IFollowedPlace
{
    private readonly Drawable _inside;
    private readonly double _margin;

    public Frame(ICanvas canvas, Drawable inside, double margin)
    {
        inside.CheckCanBeFollowed(canvas.Stage);
        ValueChecks.CheckNotNegative(margin, nameof(margin));

        _inside = inside;
        _margin = margin;
    }

    public Point Middle => _inside.Bounds.Center;

    public double Width => _inside.Bounds.Width + 2 * _margin;

    public double Height => _inside.Bounds.Height + 2 * _margin;

    public IReadOnlyList<Drawable> Followed => [_inside];

    public string Description => $"around the {_inside.Description}";

    public Frame Copy(Copier copier) => new(_inside.Canvas, copier.CopyOrSame(_inside), _margin);
}

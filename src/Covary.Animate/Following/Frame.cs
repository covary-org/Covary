using Covary.Animate.Staging;
using Covary.Numerics;

namespace Covary.Animate.Following;

/// <summary>The box around a thing, with some room on each side.</summary>
internal sealed class Frame : IFollowedPlace
{
    private readonly Drawable _inside;
    private readonly double _margin;

    public Frame(ICanvas canvas, Drawable inside, double margin)
    {
        inside.StartToBeFollowed(canvas.Stage);
        ValueChecks.CheckNotNegative(margin, nameof(margin));

        _inside = inside;
        _margin = margin;
    }

    public Point Middle => Inside.Center;

    public double Width => Inside.Width + 2 * _margin;

    public double Height => Inside.Height + 2 * _margin;

    public IReadOnlyList<Drawable> Followed => [_inside];

    public string Description => $"around the {_inside.Description}";

    private Box Inside => _inside.Stage.Memory.Once(this, nameof(Inside), () => _inside.Bounds);

    public Frame Copy(Copier copier) => new(_inside.Canvas, copier.CopyOrSame(_inside), _margin);
}

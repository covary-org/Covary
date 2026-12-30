using Covary.Animate.Staging;
using Covary.Numerics;

namespace Covary.Animate.Following;

/// <summary>The box around one or several things, with some room on each side.</summary>
internal sealed class Frame : IFollowedPlace
{
    private readonly ICanvas _canvas;
    private readonly Drawable[] _inside;
    private readonly double _margin;

    public Frame(ICanvas canvas, Drawable[] around, double margin)
    {
        if (around.Length == 0) throw new ArgumentException("There is nothing to go around", nameof(around));
        var missing = Array.IndexOf(around, null);
        if (missing >= 0) throw new ArgumentException($"around[{missing}] is null", nameof(around));
        foreach (var it in around) it.Followers.Add(canvas.Stage);
        ValueChecks.CheckNotNegative(margin, nameof(margin));

        _canvas = canvas;
        _inside = around;
        _margin = margin;
    }

    public Point Middle => Inside.Center;

    public double Width => Inside.Width + 2 * _margin;

    public double Height => Inside.Height + 2 * _margin;

    public IReadOnlyList<Drawable> Followed => _inside;

    public string Description => _inside is [var only]
        ? $"around the {only.Description}"
        : $"around {_inside.Length} things from the {_inside[0].Description} to the {_inside[^1].Description}";

    private Box Inside => _canvas.Stage.Memory.Once(
        this, nameof(Inside), () => Box.Around([.. _inside.SelectMany(it => it.Bounds.Corners)]));

    public Frame Copy(Copier copier) => new(_canvas, [.. _inside.Select(copier.CopyOrSame)], _margin);
}

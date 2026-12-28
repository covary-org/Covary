using Covary.Animate.Drawing;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>A shape with an inside.</summary>
public abstract class FilledShape : Drawable
{
    private readonly Track<SceneColor?> _fill;
    private readonly Track<SceneColor?> _outline;
    private readonly Track<double> _lineWidth;

    private protected FilledShape(ICanvas canvas, Point center, SceneColor? fill, SceneColor? outline)
        : base(canvas, center)
    {
        // with neither there would be nothing to see
        var line = fill is null ? outline ?? SceneColor.Ink : outline;

        _fill = Properties.Add(nameof(Fill), fill, SceneColor.Lerp);
        _outline = Properties.Add(nameof(Outline), line, SceneColor.Lerp);
        _lineWidth = Properties.Add(
            nameof(LineWidth), Stage.Theme.LineWidth, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>The colour of its inside, or null if one can see through it.</summary>
    public SceneColor? Fill { get => _fill.Now; set => _fill.Now = value; }

    /// <summary>The colour of the line around it, or null if there is none.</summary>
    public SceneColor? Outline { get => _outline.Now; set => _outline.Now = value; }

    /// <summary>Of the outline, in 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    internal sealed override IReadOnlyList<Piece> OwnPieces() =>
        [new Area(OwnCorners(), Fill, Outline is { } color ? new Stroke(color, LineWidth) : null)];

    /// <summary>The points around it, anticlockwise where it has a choice. Its middle is (0, 0).</summary>
    private protected abstract IReadOnlyList<Point> OwnCorners();
}

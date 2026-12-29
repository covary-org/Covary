using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>A shape with an inside.</summary>
public abstract class FilledShape : Drawable
{
    private readonly Track<SceneColor?> _fill;
    private readonly Track<SceneColor?> _outline;
    private readonly Track<double> _lineWidth;

    private protected FilledShape(
        ICanvas canvas,
        Point center,
        SceneColor? fill,
        SceneColor? outline,
        double? lineWidth = null,
        bool dashed = false,
        IFollowedPlace? follows = null)
        : base(canvas, center, follows)
    {
        if (fill is not null && outline is null && (lineWidth is not null || dashed))
        {
            throw new ArgumentException(
                "There is only a fill, and the line width and the dashes are those of an outline. Give an outline, or "
                + "leave them out: lineWidth: null, dashed: false",
                nameof(outline));
        }

        // with neither there would be nothing to see
        var line = fill is null ? outline ?? SceneColor.Ink : outline;

        _fill = Properties.Add(nameof(Fill), fill, SceneColor.Lerp);
        _outline = Properties.Add(nameof(Outline), line, SceneColor.Lerp);
        _lineWidth = Properties.Add(
            nameof(LineWidth), lineWidth ?? Stage.Theme.LineWidth, double.Lerp, ValueChecks.CheckPositive);
        IsDashed = dashed;
    }

    /// <summary>The colour of its inside, or null if one can see through it.</summary>
    public SceneColor? Fill { get => _fill.Now; set => _fill.Now = value; }

    /// <summary>The colour of the line around it, or null if there is none.</summary>
    public SceneColor? Outline { get => _outline.Now; set => _outline.Now = value; }

    /// <summary>Of the outline, in 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    private protected bool IsDashed { get; private set; }

    internal override SceneColor ColorOfLabel => Outline ?? Fill ?? SceneColor.Ink;

    internal override SceneColor? ColorInside => Fill;

    /// <summary>
    /// Goes to another colour. That is the one of its fill or, if it has none, of its outline, and the other stays as
    /// it is. Say so if one should still see through it: <c>Rust.WithOpacity(0.3)</c>.
    /// </summary>
    public Animation Recolor(SceneColor color) => MakeChange(nameof(Recolor), timing =>
    {
        var isFilled = Stage.Clock.Hold(timing, () => Fill) is not null;
        (isFilled ? _fill : _outline).ChangeTo(color, timing);
    });

    internal override IReadOnlyList<Piece> OwnPieces() => PiecesAround(OwnCorners());

    internal sealed override Drawable CopyShape(Copier copier)
    {
        var copy = CopyOutline(copier);
        copy._outline.StartAt(Outline); // both may have been taken away
        copy._lineWidth.StartAt(LineWidth);
        copy.IsDashed = IsDashed;

        return copy;
    }

    private protected IReadOnlyList<Piece> PiecesAround(IReadOnlyList<Point> corners) =>
        [new Area(corners, Fill, Outline is { } color ? new Stroke(color, LineWidth, IsDashed ? 1 : 0) : null)];

    /// <summary>Another one with the same points around it and the same colours.</summary>
    private protected abstract FilledShape CopyOutline(Copier copier);

    /// <summary>The points around it, anticlockwise where it has a choice. Its middle is (0, 0).</summary>
    private protected abstract IReadOnlyList<Point> OwnCorners();
}

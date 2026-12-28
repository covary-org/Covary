using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// Words, on one line or several. They are drawn as shapes, so they look the same on every computer. Their Center is
/// the point they were made at, which can be the middle of a side.
/// </summary>
public sealed class Text : Shape
{
    // for messages, where a whole paragraph would hide the rest
    private const int LongestName = 30;

    // between a label and its owner, in units of the scene
    private const double LabelGap = 0.2;

    private readonly string _words;
    private readonly Side? _anchor;
    private readonly Typesetting _typesetting;
    private readonly Track<double> _size;

    internal Text(ICanvas canvas, Point at, string words, SceneColor color, double size, Side? anchor)
        : base(canvas, at, color)
    {
        _words = words;
        _anchor = anchor;
        _typesetting = Typesetting.Set(words, anchor);
        _size = Properties.Add(nameof(Size), size, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>
    /// The height of a line in units of the scene, before Scale makes it larger. A capital letter is 0.6 of that high.
    /// Throws unless it is above 0.
    /// </summary>
    public double Size { get => _size.Now; set => _size.Now = value; }

    internal override string Description
    {
        get
        {
            var words = _words.ReplaceLineEndings(" ");
            var shown = words.Length > LongestName ? words[..LongestName] + "..." : words;

            return $"Text \"{shown}\" {Placement.Description}";
        }
    }

    /// <summary>Writes something beside its owner. See <see cref="Drawable.Label"/>.</summary>
    internal static Text MakeLabel(Drawable owner, string text, Side? side, SceneColor? color, double? size)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!owner.IsForOnePicture) owner.Stage.Clock.RefuseWhileDrawing(nameof(Label));

        // the colour of its owner would hide it on that
        var ink = color ?? (side == Side.Inside ? SceneColor.Ink : owner.ColorOfLabel);
        var label = new Text(owner.Canvas, (0, 0), text, ink, size ?? owner.Stage.Theme.TextSize, anchor: null);
        label.Placement.Free.StartBeside(new Beside(label, owner, side, LabelGap, isLabel: true));
        owner.Stage.AddLabel(owner, label);

        return label;
    }

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var place = new Similarity((0, 0), angle: 0, Size / Canvas.Unit);

        return [new Silhouette(_typesetting.Letters, _typesetting.Box, place, Color) { Words = _words }];
    }

    internal override Drawable CopyShape(Copier copier) =>
        new Text(copier.CopyOrSame(Canvas), (0, 0), _words, Color, Size, _anchor);
}

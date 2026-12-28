using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// Words, on one line or several. They are drawn as shapes, so they look the same on every computer. Their Center is
/// the point they were made at, which can be the middle of a side.
/// </summary>
public sealed class Text : Shape
{
    // for messages, where a whole paragraph would hide the rest
    private const int LongestName = 30;

    private readonly string _words;
    private readonly Side? _anchor;
    private readonly Typesetting _typesetting;
    private readonly Track<double> _size;

    internal Text(ICanvas canvas, Point at, string words, SceneColor color, double? size, Side? anchor = null)
        : base(canvas, at, color)
    {
        _words = words;
        _anchor = anchor;
        _typesetting = Typesetting.Set(words, anchor);
        _size = Properties.Add(
            nameof(Size), size ?? canvas.Stage.Theme.TextSize, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>
    /// The height of a line in units of the scene, before Scale makes it larger. A capital letter is 0.6 of that high.
    /// Throws unless it is above 0.
    /// </summary>
    public double Size { get => _size.Now; set => _size.Now = value; }

    internal override string Kind
    {
        get
        {
            var words = _words.ReplaceLineEndings(" ");
            var shown = words.Length > LongestName ? words[..LongestName] + "..." : words;

            return $"Text \"{shown}\"";
        }
    }

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var place = new Similarity((0, 0), angle: 0, Size / Canvas.Unit);

        return [new Silhouette(_typesetting.Letters, _typesetting.Box, place, Color) { Words = _words }];
    }

    internal override Drawable CopyShape(Copier copier) =>
        new Text(copier.CopyOrSame(Canvas), (0, 0), _words, Color, Size, _anchor);
}

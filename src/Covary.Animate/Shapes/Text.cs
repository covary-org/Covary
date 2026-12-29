using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Morphing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// Words, on one line or several. They are drawn as shapes, so they look the same on every computer. Words with an
/// anchor were put somewhere by the middle of that side, but their Center is their middle too.
/// </summary>
public sealed class Text : Shape
{
    // for messages, where a whole paragraph would hide the rest
    private const int LongestName = 30;

    private readonly Side? _anchor;
    private readonly Track<Wording> _wording;
    private readonly LastResult<(Wording From, Wording To), Morph> _morph =
        new(it => new Morph(it.From.Pieces, it.To.Pieces));
    private readonly Track<double> _size;

    internal Text(ICanvas canvas, Point at, string words, SceneColor color, double? size, Side? anchor = null)
        : base(canvas, at, color)
    {
        _anchor = anchor;
        _wording = Properties.Add(nameof(ChangeTo), Wording.Of(words, anchor), Mix);
        _size = Properties.Add(
            nameof(Size), size ?? canvas.Stage.Theme.TextSize, double.Lerp, ValueChecks.CheckPositive);

        if (anchor is not null)
        {
            Placement.Free.HoldAt(
                find: () => (0, 0),
                findArm: () => Growth.Map(_wording.Now.Box.Center),
                () => Description,
                mover: "a change of its words, its Size or its plane");
        }
    }

    /// <summary>
    /// The height of a line in units of the scene, before Scale makes it larger. A capital letter is 0.6 of that high.
    /// When it changes, the middle stays where it is or, with an anchor, that side does. Throws unless it is above 0.
    /// </summary>
    public double Size { get => _size.Now; set => _size.Now = value; }

    internal override string Kind
    {
        get
        {
            var words = _wording.At(Stage.Clock.Now).Words.ReplaceLineEndings(" ");
            var shown = words.Length > LongestName ? words[..LongestName] + "..." : words;

            return $"Text \"{shown}\"";
        }
    }

    // from the typesetting, where a line is 1 high
    private Similarity Growth => Similarity.ScaleAbout((0, 0), Size / Canvas.Unit);

    /// <summary>
    /// Changes what it says. Letters that stay go to their new places, and the others fade. An anchor stays where it
    /// is, and so does the middle if there is none. Throws if a letter has no outline.
    /// </summary>
    public Animation ChangeTo(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var wording = Wording.Of(text, _anchor);

        return MakeChange(nameof(ChangeTo), timing => _wording.ChangeTo(wording, timing));
    }

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var (growth, color) = (Growth, Color);

        return [.. _wording.Now.Pieces.Select(piece => piece with { Place = growth, Color = color })];
    }

    internal override Drawable CopyShape(Copier copier)
    {
        var copy = new Text(copier.CopyOrSame(Canvas), (0, 0), "", Color, Size, _anchor);
        copy._wording.StartAt(_wording.Now);

        return copy;
    }

    private Wording Mix(Wording from, Wording to, double fraction) => fraction switch
    {
        0 => from,
        1 => to,
        _ => from.Toward(to, _morph.For((from, to)), fraction),
    };
}

using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Placing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Shapes;

/// <summary>
/// Some words of a <see cref="Text"/>, from <c>text["quick"]</c>. They look as before and go along with the text, and
/// are a thing of their own as well: they can take another colour, move, fade, be pointed at or turn into something.
/// </summary>
/// <remarks>
/// The rest of the text stays where it is. They have the colour of the text until they get one of their own. A copy of
/// them belongs to no text any more.
/// </remarks>
public sealed class Part : Shape
{
    // null for a copy, which stands alone
    private readonly Text? _text;
    private readonly Excerpt _excerpt;

    // from the typesetting to a copy. Before that it goes by the text, whose size can change
    private readonly double _growth;

    // for a copy, those of the letters. The numbers in the text have gone with that
    private readonly Silhouette _letters;

    /// <summary>Of a text, which has to take them out of its own letters.</summary>
    internal Part(Text text, Excerpt excerpt, Silhouette letters, Moment takenAt)
        : base(text.Canvas, (0, 0), color: null)
    {
        (_text, _excerpt, _letters, TakenAt) = (text, excerpt, letters, takenAt);
        Placement.Free.HoldAt(
            find: () => text.Growth.Map(excerpt.Box.Center),
            findArm: () => (0, 0),
            () => Description,
            mover: "a change of the size of its text, or of its plane,",
            isOfWords: true);
        Surroundings.Join(text, new Carrier(text.Placement.Free, (0, 0), keepsShape: true));
    }

    private Part(ICanvas canvas, Part original) : base(canvas, (0, 0), original.Color)
    {
        (_excerpt, _letters) = (original._excerpt, original._letters);
        _growth = original.Growth;
    }

    /// <summary>Since when the text has not drawn them itself.</summary>
    internal Moment TakenAt { get; }

    /// <summary>Which words they are.</summary>
    internal Excerpt Excerpt => _excerpt;

    internal override string Kind => $"Part \"{Text.Shorten(_excerpt.Words)}\"";

    private protected override SceneColor ColorOfText => _text!.Color;

    private double Growth => _text?.Growth.Scale ?? _growth;

    internal override IReadOnlyList<Piece> OwnPieces() =>
    [
        _letters with
        {
            Place = new Similarity(-Growth * _excerpt.Box.Center, angle: 0, Growth),
            Color = Color,
            InWhole = _text is null ? null : new LettersInWhole(_text, _excerpt.Numbers, _text.CountOfLetters),

            // the text says all of its words already
            Words = _text is null ? _excerpt.Words : null,
        },
    ];

    internal override Drawable CopyShape(Copier copier)
    {
        var canvas = copier.CopyOrSame(Canvas);
        if (_text is null || !copier.Copies(_text)) return new Part(canvas, this);

        var copy = copier.CopyOrSame(_text).TakeOut(_excerpt, takenAt: default);
        copy.StartWithColorOf(this);

        return copy;
    }
}

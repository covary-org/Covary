using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Morphing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// Words, on one line or several. They are drawn as shapes, so they look the same on every computer. With an anchor
/// they are held at the middle of that side: it stays where it is while they get longer, grow or turn. Their Center is
/// their middle all the same.
/// </summary>
public sealed class Text : Shape
{
    // for messages, where a whole paragraph would hide the rest
    private const int LongestName = 30;

    private readonly Side? _anchor;
    private readonly Font _font;
    private readonly Track<Wording> _wording;
    private readonly LastResult<(Wording From, Wording To), Morph> _morph =
        new(it => new Morph(it.From.Pieces, it.To.Pieces));
    private readonly Track<double> _size;
    private readonly List<Part> _parts = [];

    // when it stops changing what it says, if it ever does
    private Moment _knownFrom;

    internal Text(
        ICanvas canvas,
        Point at,
        string words,
        SceneColor color,
        double? size,
        Side? anchor = null,
        Font font = Font.Regular)
        : base(canvas, at, color)
    {
        (_anchor, _font) = (anchor, font);
        _wording = Properties.Add(nameof(ChangeTo), Wording.Of(words, anchor, font), Mix);
        _size = Properties.Add(
            nameof(Size), size ?? canvas.Stage.Theme.TextSize, double.Lerp, ValueChecks.CheckPositive);

        if (anchor is not null)
        {
            Placement.Free.HoldAt(
                find: () => (0, 0),
                findArm: () => Growth.Map(_wording.Now.Box.Center),
                () => Description,
                mover: "a change of its words or its plane, or of how large or how far turned it is,",
                isOfWords: true);
        }
    }

    /// <summary>
    /// The height of a line in units of the scene, before Scale makes it larger. A capital letter is 0.6 of that high.
    /// Throws unless it is above 0.
    /// </summary>
    public double Size { get => _size.Now; set => _size.Now = value; }

    internal override string Kind => $"Text \"{Shorten(_wording.At(Stage.Clock.Now).Words)}\"";

    /// <summary>The words that have been taken out of it, which are things of their own.</summary>
    internal IReadOnlyList<Part> TakenOut => _parts;

    /// <summary>Takes the coordinates of the typesetting, where a line is 1 high, to those of the text.</summary>
    internal Similarity Growth => Similarity.ScaleAbout((0, 0), Size / Canvas.Unit);

    // while the text changes what it says there are several pieces, and then nothing can be taken out
    private Silhouette AllLetters => _wording.Now.Pieces.Single();

    /// <summary>
    /// Some of its words, as a thing of its own that still goes along with the text: <c>text["quick"].Recolor(Red)</c>.
    /// They have to be written exactly so, also within a longer word. Throws if they are not there, or more than once.
    /// </summary>
    /// <remarks>
    /// The same words are always the same thing. Throws if they share letters with others that have been taken, or
    /// while the text comes, goes or changes what it says.
    /// </remarks>
    public Part this[string words]
    {
        get
        {
            var starts = Find(words);
            if (starts.Count > 1)
            {
                throw new ArgumentException(
                    $"\"{Shorten(words)}\" is in the {Description} {starts.Count} times. Say which: 0 for the first is "
                    + $"text[\"{Shorten(words)}\", 0]",
                    nameof(words));
            }

            return Take(words, starts[0]);
        }
    }

    /// <summary>The same for words that are there several times. The occurrence is counted from 0.</summary>
    public Part this[string words, int occurrence]
    {
        get
        {
            var starts = Find(words);
            if (occurrence < 0 || occurrence >= starts.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(occurrence),
                    occurrence,
                    $"\"{Shorten(words)}\" is in the {Description} {starts.Count} times, counted from 0");
            }

            return Take(words, starts[occurrence]);
        }
    }

    /// <summary>
    /// Changes what it says. Letters that stay go to their new places, and the others fade. Throws if a letter has no
    /// outline, or if some of its words have been taken out, as nobody knows what becomes of them.
    /// </summary>
    public Animation ChangeTo(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var wording = Wording.Of(text, _anchor, _font);

        return MakeChange(nameof(ChangeTo), timing =>
        {
            if (_parts is [var part, ..])
            {
                throw new InvalidOperationException(
                    $"The {Description} cannot change what it says, as the {part.Kind} is a thing of its own. Let it "
                    + "turn into a new text with TurnInto");
            }

            _wording.ChangeTo(wording, timing);
            if (timing.End > _knownFrom) _knownFrom = timing.End;
        });
    }

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var (growth, color, now) = (Growth, Color, Stage.Clock.Now);
        var taken = _parts.Where(part => part.TakenAt <= now).SelectMany(part => part.Excerpt.Numbers).ToHashSet();
        var pieces = taken.Count == 0 ? _wording.Now.Pieces : [WithoutTaken(taken)];

        return [.. pieces.Select(piece => piece with { Place = growth, Color = color })];
    }

    internal static string Shorten(string words)
    {
        words = words.ReplaceLineEndings(" ");

        return words.Length > LongestName ? words[..LongestName] + "..." : words;
    }

    /// <summary>
    /// Makes some of its words a thing of their own, which this does not draw any more from a time on.
    /// </summary>
    internal Part TakeOut(Excerpt excerpt, Moment takenAt)
    {
        var all = AllLetters;
        var others = Enumerable.Range(0, all.Parts.Count).Except(excerpt.Numbers).ToHashSet();
        var letters = all.Without(others) with
        {
            Box = excerpt.Box,
            InWhole = new LettersInWhole(this, excerpt.Numbers, all.Parts.Count),
        };

        var part = new Part(this, excerpt, letters, takenAt);
        _parts.Add(part);

        return part;
    }

    internal override Drawable CopyShape(Copier copier)
    {
        var copy = new Text(copier.CopyOrSame(Canvas), (0, 0), "", Color, Size, _anchor, _font);
        copy._wording.StartAt(_wording.Now);

        return copy;
    }

    private IReadOnlyList<int> Find(string words)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(words);
        var starts = Typesetting.Set(_wording.Now.Words, _anchor, _font).Find(words.ReplaceLineEndings("\n"));

        return starts.Count > 0 ? starts : throw new ArgumentException(
            $"There is no \"{Shorten(words)}\" in the {Description}", nameof(words));
    }

    private Part Take(string words, int start)
    {
        var length = words.ReplaceLineEndings("\n").Length;
        var excerpt = Typesetting.Set(_wording.Now.Words, _anchor, _font).Take(start, length);
        if (_parts.Find(part => part.Excerpt.Numbers.Intersect(excerpt.Numbers).Any()) is { } other)
        {
            return other.Excerpt.Numbers.SequenceEqual(excerpt.Numbers) ? other : throw new InvalidOperationException(
                $"\"{Shorten(words)}\" has letters that belong to the {other.Kind}, which is a thing of its own");
        }

        if (!IsFromHere) Stage.Clock.RefuseWhileDrawing("Taking words out of a text that was made elsewhere");
        if (_knownFrom > Stage.Clock.Now || _wording.Now.Pieces is not [{ Words: not null }])
        {
            throw new InvalidOperationException(
                $"The {Description} is still to change what it says, until {_knownFrom}. Take words out of it after "
                + "that");
        }

        Stage.Cast.CheckCanTakeWords(this);
        var part = TakeOut(excerpt, Stage.Clock.Now);
        Stage.Cast.AddWords(this, part);

        return part;
    }

    private Silhouette WithoutTaken(HashSet<int> taken)
    {
        var all = AllLetters;
        int[] left = [.. Enumerable.Range(0, all.Parts.Count).Where(number => !taken.Contains(number))];

        return all.Without(taken) with { InWhole = new LettersInWhole(this, left, all.Parts.Count), Words = all.Words };
    }

    private Wording Mix(Wording from, Wording to, double fraction) => fraction switch
    {
        0 => from,
        1 => to,
        _ => from.Toward(to, _morph.For((from, to)), fraction),
    };
}

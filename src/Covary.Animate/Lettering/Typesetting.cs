using System.Text;
using Covary.Animate.Geometry;

namespace Covary.Animate.Lettering;

/// <summary>
/// A text as outlines: letters side by side, and lines one under the other. Each line is 1 high, and (0, 0) is where
/// the text is held: in its middle, or in the middle of one of its sides.
/// </summary>
internal sealed class Typesetting
{
    private readonly string _text;
    private readonly Line[] _lines;

    private Typesetting(string text, Line[] lines, Box box)
    {
        _text = text;
        _lines = lines;
        Box = box;
        Letters = [.. lines.SelectMany(line => line.Letters).Where(IsSeen).Select(it => it.Outline)];
        WordOf = [.. NumberWords(lines)];
    }

    /// <summary>Those that can be seen, in the order in which they are read.</summary>
    public IReadOnlyList<Outline> Letters { get; }

    /// <summary>The number of the word that each of them is in. Words end at a space or at the end of a line.</summary>
    public IReadOnlyList<int> WordOf { get; }

    /// <summary>
    /// As high as its lines and as wide as the longest, whatever the letters. So a and b stand on the same height when
    /// each is put beside something.
    /// </summary>
    public Box Box { get; }

    /// <summary>
    /// Sets a text. Held at the left or the right, its lines are flush with that side, and otherwise they are centered.
    /// Throws if a letter has no outline, or if the anchor is Inside.
    /// </summary>
    public static Typesetting Set(string text, Side? anchor, Font font = Font.Regular)
    {
        var letters = Lettering.Letters.Of(font);

        text = Clean(text);
        var lines = text.Split('\n');
        foreach (var line in lines) letters.Check(line, nameof(text));

        var set = lines.Select(line => PutSideBySide(line, letters)).ToArray();
        var box = PlaceBox(set.Max(line => line.Width), lines.Length, anchor);
        var toLeft = anchor switch { Side.Left => 0, Side.Right => 1, _ => 0.5 };

        return new Typesetting(
            text,
            [
                .. set.Select((line, i) => line.MoveBy((
                    box.Left + toLeft * (box.Width - line.Width),
                    box.Top - i - 0.5))),
            ],
            box);
    }

    /// <summary>
    /// The text without what has no outline and says nothing here. The line ends are those of the file with the script,
    /// which are others on Windows. The marks for the direction of writing are what .NET puts before a minus on a
    /// computer that is set to Hebrew or Arabic.
    /// </summary>
    public static string Clean(string text) => text.ReplaceLineEndings("\n")
        .Replace("\u200E", "").Replace("\u200F", "").Replace("\u061C", "");

    /// <summary>Where some words begin, each time that they are there. They are cleaned, and written exactly so.</summary>
    public IReadOnlyList<int> Find(string words)
    {
        var starts = new List<int>();
        for (var from = 0; _text.IndexOf(words, from, StringComparison.Ordinal) is var start and >= 0;)
        {
            starts.Add(start);
            from = start + words.Length;
        }

        return starts;
    }

    /// <summary>The words that begin at a character of the text and have so many of them.</summary>
    public Excerpt Take(int start, int length)
    {
        var (numbers, corners) = (new List<int>(), new List<Point>());
        var (character, number) = (0, 0);
        foreach (var line in _lines)
        {
            foreach (var letter in line.Letters)
            {
                if (character >= start && character < start + length)
                {
                    var from = letter.Outline.Offset;
                    corners.AddRange([from - (0, 0.5), from + (letter.Width, 0.5)]);
                    if (IsSeen(letter)) numbers.Add(number);
                }

                character += letter.Characters;
                if (IsSeen(letter)) number++;
            }

            character++; // the line break
        }

        return new Excerpt(_text.Substring(start, length), numbers, Box.Around(corners));
    }

    /// <summary>For each letter that can be seen, the number of the word it is in.</summary>
    private static IEnumerable<int> NumberWords(Line[] lines)
    {
        var word = 0;
        foreach (var line in lines)
        {
            foreach (var letter in line.Letters)
            {
                if (IsSeen(letter)) yield return word;
                else word++;
            }

            word++;
        }
    }

    private static Line PutSideBySide(string line, Letters font)
    {
        var letters = new List<LetterInLine>();
        var x = 0.0;
        Rune? before = null;
        foreach (var rune in line.EnumerateRunes())
        {
            if (before is { } first) x += font.KerningOf(first, rune);
            var letter = font.Find(rune);
            letters.Add(new LetterInLine(letter.Outline.MoveBy((x, 0)), letter.Width, rune.Utf16SequenceLength));
            x += letter.Width;
            before = rune;
        }

        return new Line(letters, x);
    }

    // a space has no outline
    private static bool IsSeen(LetterInLine letter) => letter.Outline.Lines.Count > 0;

    private static Box PlaceBox(double width, double height, Side? anchor)
    {
        Point center = anchor switch
        {
            null => (0, 0),
            Side.Left => (width / 2, 0),
            Side.Right => (-width / 2, 0),
            Side.Above => (0, -height / 2),
            Side.Below => (0, height / 2),
            _ => throw new ArgumentException(
                $"The anchor is {anchor}, but has to be a side of the text. Without one it is held in its middle",
                nameof(anchor)),
        };

        return new Box(
            center.X - width / 2, center.Y - height / 2, center.X + width / 2, center.Y + height / 2);
    }

    /// <summary>One letter in its place, or a space.</summary>
    /// <param name="Outline">Its edge. The offset is where the letter starts, in the middle of the line.</param>
    /// <param name="Width">How far to the right the next one starts, without kerning.</param>
    /// <param name="Characters">How many it takes in a string, which is 2 for a few rare ones.</param>
    private readonly record struct LetterInLine(Outline Outline, double Width, int Characters);

    private sealed record Line(IReadOnlyList<LetterInLine> Letters, double Width)
    {
        public Line MoveBy(Point offset) => this with
        {
            Letters = [.. Letters.Select(letter => letter with { Outline = letter.Outline.MoveBy(offset) })],
        };
    }
}

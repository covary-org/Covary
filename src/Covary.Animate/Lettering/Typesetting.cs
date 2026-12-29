using System.Text;
using Covary.Animate.Geometry;

namespace Covary.Animate.Lettering;

/// <summary>
/// A text as outlines: letters side by side, and lines one under the other. Each line is 1 high, and (0, 0) is where
/// the text is held: in its middle, or in the middle of one of its sides.
/// </summary>
internal sealed class Typesetting
{
    private Typesetting(IReadOnlyList<Outline> letters, IReadOnlyList<int> wordOf, Box box) =>
        (Letters, WordOf, Box) = (letters, wordOf, box);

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
    public static Typesetting Set(string text, Side? anchor)
    {
        // a text over several lines of code has the line ends of the file, which are others on Windows
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        foreach (var line in lines) Lettering.Letters.Check(line, nameof(text));

        var letters = lines.Select(PutSideBySide).ToArray();
        var widths = letters.Select(line => line.Width).ToArray();
        var box = PlaceBox(widths.Max(), lines.Length, anchor);
        var toLeft = anchor switch { Side.Left => 0, Side.Right => 1, _ => 0.5 };

        return new Typesetting(
            [
                .. letters.Index().SelectMany(line => line.Item.Letters.Select(letter => letter.Outline.MoveBy((
                    letter.X + box.Left + toLeft * (box.Width - line.Item.Width),
                    box.Top - line.Index - 0.5))))
            ],
            [.. NumberWords(lines)],
            box);
    }

    /// <summary>For each letter that can be seen, the number of the word it is in.</summary>
    private static IEnumerable<int> NumberWords(string[] lines)
    {
        var word = 0;
        foreach (var line in lines)
        {
            foreach (var letter in line.EnumerateRunes().Select(Lettering.Letters.Find))
            {
                if (letter.Outline.Lines.Count > 0) yield return word;
                else word++;
            }

            word++;
        }
    }

    private static (List<(double X, Outline Outline)> Letters, double Width) PutSideBySide(string line)
    {
        var letters = new List<(double, Outline)>();
        var x = 0.0;
        Rune? before = null;
        foreach (var rune in line.EnumerateRunes())
        {
            if (before is { } first) x += Lettering.Letters.KerningOf(first, rune);
            var letter = Lettering.Letters.Find(rune);
            if (letter.Outline.Lines.Count > 0) letters.Add((x, letter.Outline));
            x += letter.Width;
            before = rune;
        }

        return (letters, x);
    }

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
}

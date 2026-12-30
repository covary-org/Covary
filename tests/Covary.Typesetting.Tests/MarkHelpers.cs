namespace Covary.Typesetting.Tests;

/// <summary>Picks marks out of a formula by what they show.</summary>
internal static class MarkHelpers
{
    // a letter of a formula is italic, which is another character than the one that is typed
    private const int ItalicA = 0x1D44E;

    /// <summary>The only mark for a character. An x is the italic letter, and anything else is itself.</summary>
    public static Mark Glyph(this Formula formula, char character) => formula.Marks.Single(
        mark => mark.Character?.Value == (char.IsAsciiLetterLower(character) ? ItalicA + character - 'a' : character));

    public static Mark Bar(this Formula formula) => formula.Marks.Single(mark => mark.Character is null);

    /// <summary>
    /// The characters that are drawn, with | for a bar, where TeX writes italic letters as plain ones.
    /// </summary>
    public static string Text(this IEnumerable<Mark> marks) => string.Concat(marks.Select(mark =>
        mark.Character?.ToString().Normalize(System.Text.NormalizationForm.FormKC) ?? "|"));

    /// <summary>The left, lowest, right and highest point of what is drawn, as far as its corners say.</summary>
    public static (double Left, double Bottom, double Right, double Top) Edges(this Mark mark)
    {
        var points = mark.Outline.SelectMany(line => line).Select(curve => curve.From).ToArray();

        return (
            mark.X + mark.Size * points.Min(point => point.X), mark.Y + mark.Size * points.Min(point => point.Y),
            mark.X + mark.Size * points.Max(point => point.X), mark.Y + mark.Size * points.Max(point => point.Y));
    }
}

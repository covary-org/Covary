using System.Text;
using Covary.Typesetting.Fonts;

namespace Covary.Typesetting;

/// <summary>
/// One thing to draw in a formula: a glyph, such as a letter, or a bar, such as the line of a fraction. A point (x, y)
/// of its outline goes to $(X + \text{Size} \cdot x, Y + \text{Size} \cdot y)$, with y upwards.
/// </summary>
public sealed class Mark
{
    private readonly Glyph? _glyph;

    /// <summary>A glyph with its origin at (0, 0).</summary>
    internal Mark(Glyph glyph, int character, double size, int start, int end)
        : this(glyph, new Rune(character), glyph.Outline, 0, 0, size, start, end)
    {
    }

    /// <summary>A bar with its lower left corner at (0, 0).</summary>
    internal Mark(double width, double height, int start, int end)
        : this(null, null, Rectangle(width, height), 0, 0, 1, start, end)
    {
    }

    private Mark(
        Glyph? glyph, Rune? character, IReadOnlyList<IReadOnlyList<CubicBezier>> outline,
        double x, double y, double size, int start, int end)
    {
        (_glyph, Character, Outline) = (glyph, character, outline);
        (X, Y, Size) = (x, y, size);
        (Start, End) = (start, end);
    }

    /// <summary>
    /// The character that it stands for, or null for a bar. x and x in a script are the same character with different
    /// outlines. A letter has the character of its alphabet: x is U+1D465, and a bold x is U+1D431.
    /// </summary>
    /// <remarks>
    /// A tall bracket can be put together from several marks, which all have the character of the bracket.
    /// </remarks>
    public Rune? Character { get; }

    /// <summary>How far right of the start of the formula its origin is, in em.</summary>
    public double X { get; }

    /// <summary>How far above the baseline of the formula its origin is, in em.</summary>
    public double Y { get; }

    /// <summary>The scale of its outline: 1, or 0.7 in a script and 0.5 in a script of a script.</summary>
    public double Size { get; }

    /// <summary>
    /// Its edge, as closed lines around its origin, with an em as the unit. A line around a hole, as in o, goes round
    /// the other way. Where lines cross, fill by the nonzero rule.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<CubicBezier>> Outline { get; }

    /// <summary>Where the TeX that it was read from begins, as an index into the string.</summary>
    public int Start { get; }

    /// <summary>The index after the last character of the TeX that it was read from.</summary>
    /// <remarks>A letter of \sin has all of \sin, and the bar of a fraction has all of the fraction.</remarks>
    public int End { get; }

    /// <summary>The number of the glyph in the original font, or 0 for a bar.</summary>
    internal int GlyphNumber => _glyph?.Number ?? 0;

    internal Mark MoveBy(double x, double y) => new(_glyph, Character, Outline, X + x, Y + y, Size, Start, End);

    private static IReadOnlyList<IReadOnlyList<CubicBezier>> Rectangle(double width, double height)
    {
        (double X, double Y)[] corners = [(0, 0), (width, 0), (width, height), (0, height)];

        return [[.. corners.Select((corner, i) => CubicBezier.Straight(corner, corners[(i + 1) % 4]))]];
    }
}

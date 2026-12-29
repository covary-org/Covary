using System.Globalization;

namespace Covary.Typesetting.Fonts;

/// <summary>One shape of the font, such as x, or the x for scripts. Lengths are in em, and y goes upwards.</summary>
internal sealed class Glyph(
    int number, double width, double italicCorrection, double? accentPosition,
    double height, double depth, double left, double right, string outline)
{
    // most glyphs are never drawn, so a line of numbers is only read for those that are
    private readonly Lazy<IReadOnlyList<IReadOnlyList<CubicBezier>>> _outline = new(() => ReadOutline(outline));

    /// <summary>Its number in the original font.</summary>
    public int Number => number;

    /// <summary>How far the next glyph is from this one.</summary>
    public double Width => width;

    /// <summary>How far the top of a slanted letter leans out over its width.</summary>
    public double ItalicCorrection => italicCorrection;

    /// <summary>Where the middle of an accent goes, or null for the middle of the glyph.</summary>
    public double? AccentPosition => accentPosition;

    /// <summary>How far it goes up from the baseline. It is below 0 for a glyph that is wholly under it.</summary>
    public double Height => height;

    /// <summary>How far it goes down from the baseline.</summary>
    public double Depth => depth;

    /// <summary>
    /// From its left edge to its right edge, which are not where it starts and where the next one does.
    /// </summary>
    public double InkWidth => right - left;

    public IReadOnlyList<IReadOnlyList<CubicBezier>> Outline => _outline.Value;

    // closed lines with ; between them. Each has a first point, and then pieces with , between them: the next point, or
    // two control points and the next. All points are steps from the one before
    private static IReadOnlyList<IReadOnlyList<CubicBezier>> ReadOutline(string outline)
    {
        if (outline == "") return [];

        var lines = new List<IReadOnlyList<CubicBezier>>();
        var (x, y) = (0, 0);
        foreach (var line in outline.Split(';'))
        {
            var pieces = line.Split(',');
            var start = ReadPoints(pieces[0])[0];
            var (curves, last) = (new List<CubicBezier>(), start);
            foreach (var piece in pieces.Skip(1))
            {
                var points = ReadPoints(piece);
                curves.Add(points is [var control1, var control2, var to]
                    ? new CubicBezier(last, control1, control2, to)
                    : CubicBezier.Straight(last, points[0]));
                last = points[^1];
            }

            if (last != start) curves.Add(CubicBezier.Straight(last, start));
            lines.Add(curves);
        }

        return lines;

        (double X, double Y)[] ReadPoints(string text)
        {
            var steps = text.Split(' ');
            var points = new (double X, double Y)[steps.Length / 2];
            for (var i = 0; i < points.Length; i++)
            {
                x += int.Parse(steps[2 * i], CultureInfo.InvariantCulture);
                y += int.Parse(steps[2 * i + 1], CultureInfo.InvariantCulture);
                points[i] = (x / 1000.0, y / 1000.0);
            }

            return points;
        }
    }
}

/// <summary>A piece of a bracket or an arrow that is put together, from the bottom up or from the left.</summary>
/// <param name="Glyph">What is drawn.</param>
/// <param name="StartConnector">How much of its start may lie under the piece before it.</param>
/// <param name="EndConnector">How much of its end may lie under the next piece.</param>
/// <param name="Length">Its height, or its width if it lies.</param>
/// <param name="Repeats">Whether it can be left out, or be there many times.</param>
internal readonly record struct GlyphPart(
    Glyph Glyph, double StartConnector, double EndConnector, double Length, bool Repeats);

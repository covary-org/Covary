using Covary.Typesetting.Fonts;
using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

// brackets, and other signs that come in any size
internal static partial class FormulaLayout
{
    /// <summary>Rule 19: \left and \right are as tall as what is between them, or nearly.</summary>
    private static Box SetFenced(Fenced fenced, Style style)
    {
        Box[] bodies = [.. fenced.Bodies.Select(body => SetRow(body, style))];
        var axis = Measure(AxisHeight, style);
        var half = bodies.Max(body => Math.Max(body.Height - axis, body.Depth + axis));
        var size = LeastSize(2 * half);

        var (x, parts) = (0.0, new List<(double X, double Y, Box Box)>());
        for (var i = 0; i < fenced.Delimiters.Count; i++)
        {
            var delimiter = SetDelimiter(fenced.Delimiters[i], size, style, fenced);
            parts.Add((x, 0, delimiter));
            x += delimiter.Width;
            if (i == bodies.Length) break;

            parts.Add((x, 0, bodies[i]));
            x += bodies[i].Width;
        }

        return Box.Combine(x, parts);
    }

    // brackets may be a little shorter than what is in them: down to 901 thousandths of it, or by 5 points. Plain TeX
    // calls these numbers \delimiterfactor and \delimitershortfall
    private static double LeastSize(double height) => Math.Max(0.901 * height, height - 0.5);

    // \big is \left around nothing that is 1.2 times as tall as a plain bracket, and \Big around 1.5 times as much. It
    // takes the room of that, also if its glyph is a little shorter
    private static Box SetSizedDelimiter(SizedDelimiter delimiter)
    {
        var plain = Font.Find('(');
        var size = 1.2 * delimiter.Scale * (plain.Height + plain.Depth);
        var box = SetDelimiter(delimiter.Character, LeastSize(size), Style.Text, delimiter);

        return box with
        {
            Height = Math.Max(box.Height, size / 2 + Font[AxisHeight]),
            Depth = Math.Max(box.Depth, size / 2 - Font[AxisHeight]),
        };
    }

    /// <summary>A bracket of at least a height, with its middle on the axis.</summary>
    private static Box SetDelimiter(int character, double height, Style style, Node source) => character == 0
        ? Box.Empty(NullDelimiterSpace)
        : CenterOnAxis(Grow(character, height, style, source), style);

    /// <summary>The first size of a sign that is tall enough, or one that is put together if none is.</summary>
    private static Box Grow(int character, double height, Style style, Node source)
    {
        var size = SizeOf(style);
        var glyph = Font.Heights(character).FirstOrDefault(glyph => (glyph.Height + glyph.Depth) * size >= height);
        if (glyph is null && Font.TallParts(character) is { } parts)
        {
            var pieces = Assemble(parts, height / size, source);
            var width = parts.Max(part => part.Glyph.Width);

            return new Box(width * size, height, 0,
            [
                .. pieces.Select(piece => new Mark(piece.Glyph, character, size, source.Start, source.End)
                    .MoveBy(0, (piece.Start + piece.Glyph.Depth) * size)),
            ]);
        }

        var box = SetGlyph(glyph ?? Font.Heights(character).Last(), character, style, source);

        return box with { Width = box.Width + box.ItalicCorrection, ItalicCorrection = 0 };
    }

    /// <summary>
    /// Puts pieces in a line that has exactly this length. Those that repeat are there as often as it needs. Neighbours
    /// overlap as much as they can, and then all of them are pulled apart alike until the length is right.
    /// </summary>
    private static List<(Glyph Glyph, double Start)> Assemble(
        IReadOnlyList<GlyphPart> parts, double length, Node source)
    {
        // the height of \left( \frac{1}{ \left( \frac{1}{... nearly doubles at each level, and 50 of them would need
        // billions of pieces
        const double Longest = 1000;
        if (length > Longest)
        {
            throw new FormatException(
                $"A bracket or an arrow would be longer than {Longest} em, at index {source.Start} of the formula");
        }

        // each piece adds its length without the least overlap, except that the first has nothing to overlap
        var leastOverlap = Font[MinConnectorOverlap];
        var once = parts.Where(part => !part.Repeats).Sum(part => part.Length - leastOverlap) + leastOverlap;
        var each = parts.Where(part => part.Repeats).Sum(part => part.Length - leastOverlap);
        var times = Math.Max(0, (int)Math.Ceiling((length - once) / each));
        GlyphPart[] pieces = [.. parts.SelectMany(part => Enumerable.Repeat(part, part.Repeats ? times : 1))];

        double[] most =
            [.. pieces.Zip(pieces.Skip(1), (one, next) => Math.Min(one.EndConnector, next.StartConnector))];
        var shortest = pieces.Sum(part => part.Length) - most.Sum();
        var slack = most.Sum(overlap => overlap - leastOverlap);
        var pull = slack > 0 ? Math.Clamp((length - shortest) / slack, 0, 1) : 0;

        var (start, placed) = (0.0, new List<(Glyph, double)>());
        for (var i = 0; i < pieces.Length; i++)
        {
            placed.Add((pieces[i].Glyph, start));
            if (i < most.Length) start += pieces[i].Length - most[i] + pull * (most[i] - leastOverlap);
        }

        return placed;
    }
}

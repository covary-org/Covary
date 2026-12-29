using Covary.Typesetting.Fonts;
using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

// accents, lines and frames
internal static partial class FormulaLayout
{
    /// <summary>
    /// Rule 12: the middle of the accent goes over the middle of a letter, which for a slanted one is further right.
    /// </summary>
    private static Box SetAccent(Accent accent, Style style)
    {
        // a letter with an accent is still a letter, whose subscript goes under its slant
        var isLetter = IsCharacter(accent);
        var body = isLetter
            ? SetNode(accent.Body[0], style.Cramped)
            : SetRow(accent.Body, accent.Kind == AccentKind.Below ? style : style.Cramped);

        var sign = accent.Kind == AccentKind.Fixed
            ? SetGlyph(Font.Find(accent.Character, style.ScriptLevel), accent.Character, style, accent)
            : SetWideAccent(accent, body.Width + body.ItalicCorrection, style);
        var x = (body.AccentPosition ?? body.Width / 2) - sign.AccentPosition!.Value;

        // the accents of the font are drawn for a letter as tall as an x, so they go up by what this one has more
        var y = accent.Kind == AccentKind.Below
            ? -body.Depth
            : body.Height - Math.Min(body.Height, Measure(AccentBaseHeight, style));

        return Box.Combine(body.Width, (x, y, sign), (0, 0, body)) with
        {
            ItalicCorrection = body.ItalicCorrection,
            AccentPosition = body.AccentPosition,
        };
    }

    // the widest that is no wider than what it is on. An arrow or a brace can be put together to be as wide
    private static Box SetWideAccent(Accent accent, double width, Style style)
    {
        var size = SizeOf(style);
        Glyph[] glyphs = [.. Font.Widths(accent.Character)];
        if (glyphs[^1].InkWidth * size <= width && Font.WideParts(accent.Character) is { } parts)
        {
            var pieces = Assemble(parts, width / size, accent).Select(piece => (piece.Start * size, 0.0,
                SetGlyph(piece.Glyph, accent.Character, style, accent)));

            return Box.Combine(width, [.. pieces]) with { AccentPosition = width / 2 };
        }

        var glyph = glyphs.LastOrDefault(glyph => glyph.InkWidth * size <= width) ?? glyphs[0];

        return SetGlyph(glyph, accent.Character, style, accent);
    }

    /// <summary>Rules 9 and 10: a line over or under something.</summary>
    private static Box SetLine(Line line, Style style)
    {
        var body = SetRow(line.Body, line.IsAbove ? style.Cramped : style);
        if (line.IsAbove)
        {
            var bar = Measure(OverbarRuleThickness, style);
            var over = Box.Combine(
                body.Width,
                SetBar(0, body.Height + Measure(OverbarVerticalGap, style), body.Width, bar, line),
                (0, 0, body));

            return over with { Height = over.Height + Measure(OverbarExtraAscender, style) };
        }

        var thickness = Measure(UnderbarRuleThickness, style);
        var under = Box.Combine(
            body.Width,
            (0, 0, body),
            SetBar(0, -body.Depth - Measure(UnderbarVerticalGap, style) - thickness, body.Width, thickness, line));

        return under with { Depth = under.Depth + Measure(UnderbarExtraDescender, style) };
    }

    /// <summary>A frame of 0.4 points, which is 3 points away from what is in it, as LaTeX has them.</summary>
    private static Box SetBoxed(Boxed boxed)
    {
        const double Thickness = 0.04;
        const double Gap = 0.3;

        var body = SetRow(boxed.Body, Style.Display);
        var (width, height) = (body.Width + 2 * (Gap + Thickness), body.Height + body.Depth + 2 * (Gap + Thickness));
        var bottom = -body.Depth - Gap - Thickness;

        return Box.Combine(
            width,
            SetBar(0, bottom + height - Thickness, width, Thickness, boxed),
            SetBar(0, bottom + Thickness, Thickness, height - 2 * Thickness, boxed),
            (Gap + Thickness, 0, body),
            SetBar(width - Thickness, bottom + Thickness, Thickness, height - 2 * Thickness, boxed),
            SetBar(0, bottom, width, Thickness, boxed));
    }
}

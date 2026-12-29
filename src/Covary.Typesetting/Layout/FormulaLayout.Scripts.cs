using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

// what is raised, lowered, above or below
internal static partial class FormulaLayout
{
    /// <summary>Rule 13: a sum is larger on a line of its own, and its middle is always on the axis.</summary>
    private static Box SetLargeOperator(LargeOperator sign, Style style)
    {
        var sizes = Font.Heights(sign.Character);
        var glyph = style.IsDisplay
            ? sizes.First(size => size.Height + size.Depth >= Font[DisplayOperatorMinHeight])
            : sizes.First();
        var box = SetGlyph(glyph, sign.Character, style, sign);

        // the width of an integral has its slant in it, unlike that of a letter. A subscript goes back by as much
        return CenterOnAxis(box with { Width = box.Width - box.ItalicCorrection }, style);
    }

    private static Box CenterOnAxis(Box box, Style style) =>
        box.Raise(Measure(AxisHeight, style) - (box.Height - box.Depth) / 2);

    private static bool HasLimits(Scripts scripts, Style style) => scripts.Limits ?? scripts.Nucleus switch
    {
        LargeOperator sign => sign.HasLimits && style.IsDisplay,
        Words words => words.HasLimits && style.IsDisplay,
        Group group => group.HasLimits, // not those of a sum in it: {\sum}_i is an ordinary atom
        _ => false,
    };

    /// <summary>Rule 13a: the limits of a sum go above and below it, in the middle.</summary>
    private static Box SetLimits(Scripts scripts, Style style)
    {
        var nucleus = SetNode(scripts.Nucleus, style);
        var above = scripts.Superscript is { } top ? SetRow(top, style.Superscript) : null;
        var below = scripts.Subscript is { } bottom ? SetRow(bottom, style.Subscript) : null;

        // an integral leans to the right, so its upper limit goes that way by half of its slant, and the lower one to
        // the left. It gets the room of its slant on both sides
        var isSign = scripts.Nucleus is LargeOperator;
        var lean = isSign ? nucleus.ItalicCorrection / 2 : 0;
        var ownWidth = nucleus.Width + nucleus.ItalicCorrection + 2 * lean;
        var width = Math.Max(ownWidth, Math.Max(above?.Width ?? 0, below?.Width ?? 0));

        var parts = new List<(double X, double Y, Box Box)> { ((width - ownWidth) / 2, 0, nucleus) };
        if (above is not null)
        {
            var rise = Math.Max(
                Measure(UpperLimitBaselineRiseMin, style),
                Measure(UpperLimitGapMin, style) + above.Depth);
            parts.Add(((width - above.Width) / 2 + lean, nucleus.Height + rise, above));
        }

        if (below is not null)
        {
            var drop = Math.Max(
                Measure(LowerLimitBaselineDropMin, style),
                Measure(LowerLimitGapMin, style) + below.Height);
            parts.Add(((width - below.Width) / 2 - lean, -nucleus.Depth - drop, below));
        }

        return Box.Combine(width, parts);
    }

    /// <summary>Rule 18: x_1^2 has its scripts above each other, with a gap between them.</summary>
    private static Box SetScripts(Scripts scripts, Style style)
    {
        var nucleus = SetNode(scripts.Nucleus, style);
        var superscript = scripts.Superscript is { } above ? SetRow(above, style.Superscript) : null;
        var subscript = scripts.Subscript is { } below ? SetRow(below, style.Subscript) : null;

        // 18a: by a letter the shifts are the same for x and for b, so that a row of them is even. By anything larger,
        // such as a bracket, they are measured from its top and its bottom
        var isCharacter = IsCharacter(scripts.Nucleus);
        var up = isCharacter ? 0 : nucleus.Height - Measure(SuperscriptBaselineDropMax, style);
        var down = isCharacter ? 0 : nucleus.Depth + Measure(SubscriptBaselineDropMin, style);

        // 18c and d: at least the usual shift, and the bottom of a superscript stays above the letters
        if (superscript is not null)
        {
            up = Math.Max(up, Measure(style.IsCramped ? SuperscriptShiftUpCramped : SuperscriptShiftUp, style));
            up = Math.Max(up, superscript.Depth + Measure(SuperscriptBottomMin, style));
        }

        if (subscript is not null)
        {
            down = Math.Max(down, Measure(SubscriptShiftDown, style));

            // 18b: a subscript alone is not too high
            if (superscript is null) down = Math.Max(down, subscript.Height - Measure(SubscriptTopMax, style));
        }

        // 18e: both keep a gap, for which the lower one moves down. If the upper one is then lower than it could be,
        // both go up
        if (superscript is not null && subscript is not null)
        {
            var bottom = up - superscript.Depth;
            down = Math.Max(down, Measure(SubSuperscriptGapMin, style) - bottom + subscript.Height);
            var rise = Math.Max(0, Measure(SuperscriptBottomMaxWithSubscript, style) - bottom);
            (up, down) = (up + rise, down - rise);
        }

        // 18f: a superscript goes past the slant of the letter, and a subscript under it
        var (parts, width) = (new List<(double X, double Y, Box Box)> { (0, 0, nucleus) }, 0.0);
        if (superscript is not null)
        {
            var x = nucleus.Width + nucleus.ItalicCorrection;
            parts.Add((x, up, superscript));
            width = x + superscript.Width;
        }

        if (subscript is not null)
        {
            parts.Add((nucleus.Width, -down, subscript));
            width = Math.Max(width, nucleus.Width + subscript.Width);
        }

        return Box.Combine(width + Measure(SpaceAfterScript, style), parts);
    }
}

using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

// one thing over another, and roots
internal static partial class FormulaLayout
{
    // TeX leaves 1.2 points on both sides of a fraction, or the bars of two neighbours would touch. It is also what
    // \left. takes
    private const double NullDelimiterSpace = 0.12;

    /// <summary>Rules 15b and d: two rows with a bar between them, whose middle is on the axis.</summary>
    private static Box SetFraction(Fraction fraction, Style style)
    {
        if (fraction.Level is { } level) style = new Style(level, IsCramped: false);
        var numerator = SetRow(fraction.Numerator, style.Numerator);
        var denominator = SetRow(fraction.Denominator, style.Denominator);
        if (fraction.HasStrut)
        {
            // as tall as a line of text, so that the bars of a continued fraction are evenly far apart
            numerator = numerator with
            {
                Height = Math.Max(numerator.Height, 0.84),
                Depth = Math.Max(numerator.Depth, 0.36),
            };
        }

        var isLarge = style.IsDisplay;
        var axis = Measure(AxisHeight, style);
        var thickness = Measure(FractionRuleThickness, style);

        // each part has its usual distance from the baseline, and moves away from the bar if it would come too close
        var up = Math.Max(
            Measure(isLarge ? FractionNumeratorDisplayStyleShiftUp : FractionNumeratorShiftUp, style),
            axis + thickness / 2
                + Measure(isLarge ? FractionNumDisplayStyleGapMin : FractionNumeratorGapMin, style) + numerator.Depth);
        var down = Math.Max(
            Measure(isLarge ? FractionDenominatorDisplayStyleShiftDown : FractionDenominatorShiftDown, style),
            thickness / 2 - axis
                + Measure(isLarge ? FractionDenomDisplayStyleGapMin : FractionDenominatorGapMin, style)
                + denominator.Height);

        var width = Math.Max(numerator.Width, denominator.Width);
        var left = NullDelimiterSpace;
        var right = fraction.HasStrut ? 0 : NullDelimiterSpace; // as \cfrac does, so that nested ones line up

        return Box.Combine(
            left + width + right,
            (left + (width - numerator.Width) / 2, up, numerator),
            (left + (width - denominator.Width) / 2, -down, denominator),
            SetBar(left, axis - thickness / 2, width, thickness, fraction));
    }

    /// <summary>Rules 15b, c and e: two rows in brackets, with a gap in place of the bar.</summary>
    private static Box SetBinomial(Binomial binomial, Style style)
    {
        if (binomial.Level is { } level) style = new Style(level, IsCramped: false);
        var top = SetRow(binomial.Top, style.Numerator);
        var bottom = SetRow(binomial.Bottom, style.Denominator);

        var isLarge = style.IsDisplay;
        var up = Measure(isLarge ? StackTopDisplayStyleShiftUp : StackTopShiftUp, style);
        var down = Measure(isLarge ? StackBottomDisplayStyleShiftDown : StackBottomShiftDown, style);
        var gap = up - top.Depth - (bottom.Height - down);
        var missing = Math.Max(0, Measure(isLarge ? StackDisplayStyleGapMin : StackGapMin, style) - gap);
        (up, down) = (up + missing / 2, down + missing / 2);

        // the brackets have a fixed size, whatever is in them: 23.9 and 10.1 points in TeX's own fonts, which are the
        // parameters 20 and 21. The table MATH has nothing for it. TeX takes them from the font of the text, also in a
        // script, where they need only 0.7 of the size
        var size = isLarge ? 2.39 : 1.01 * SizeOf(style);
        var left = SetDelimiter('(', size, Style.Text, binomial);
        var right = SetDelimiter(')', size, Style.Text, binomial);
        var width = Math.Max(top.Width, bottom.Width);

        return Box.Combine(
            left.Width + width + right.Width,
            (0, 0, left),
            (left.Width + (width - top.Width) / 2, up, top),
            (left.Width + (width - bottom.Width) / 2, -down, bottom),
            (left.Width + width, 0, right));
    }

    /// <summary>Rule 11: a root sign that is tall enough, and a bar from its top over what is in it.</summary>
    private static Box SetRoot(Root root, Style style)
    {
        var radicand = SetRow(root.Radicand, style.Cramped);
        var thickness = Measure(RadicalRuleThickness, style);
        var gap = Measure(style.IsDisplay ? RadicalDisplayStyleVerticalGap : RadicalVerticalGap, style);
        var content = radicand.Height + radicand.Depth;
        var sign = Grow(0x221A, content + gap + thickness, style, root);

        // the next size of the sign is often too tall, and then what is left over goes half above and half below
        var signHeight = sign.Height + sign.Depth;
        gap = Math.Max(gap, (gap + signHeight - content - thickness) / 2);
        var top = radicand.Height + gap + thickness;
        var body = Box.Combine(
            sign.Width + radicand.Width,
            (0, top - sign.Height, sign),
            SetBar(sign.Width, top - thickness, radicand.Width, thickness, root),
            (sign.Width, 0, radicand));
        body = body with { Height = body.Height + Measure(RadicalExtraAscender, style) };
        if (root.Degree is null) return body;

        // the 3 of a cube root is as small as TeX can make it, and stands in the bend of the sign
        var degree = SetRow(root.Degree, new Style(3, IsCramped: false));
        var before = Measure(RadicalKernBeforeDegree, style);
        var start = before + degree.Width + Measure(RadicalKernAfterDegree, style);
        var raise = Font[RadicalDegreeBottomRaisePercent] * (top + body.Depth) - body.Depth;

        return Box.Combine(start + body.Width, (before, raise, degree), (start, 0, body));
    }
}

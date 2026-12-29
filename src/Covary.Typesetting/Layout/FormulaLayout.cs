using Covary.Typesetting.Fonts;
using Covary.Typesetting.Reading;
using static Covary.Typesetting.Fonts.MathConstant;

namespace Covary.Typesetting.Layout;

/// <summary>
/// Turns a tree of nodes into a box, by the rules in appendix G of The TeXbook. The numbers of the rules are Knuth's.
/// His fonts had a few parameters for them, and an OpenType font has the table MATH, whose names are used here.
/// </summary>
internal static partial class FormulaLayout
{
    private static MathFont Font => MathFont.Shared;

    /// <summary>A formula on a line of its own.</summary>
    public static Box SetDisplay(IReadOnlyList<Node> row) => SetRow(row, Style.Display);

    private static double SizeOf(Style style) => style.Level switch
    {
        2 => Font[ScriptPercentScaleDown],
        3 => Font[ScriptScriptPercentScaleDown],
        _ => 1,
    };

    /// <summary>A measurement of the font at the size of a style.</summary>
    private static double Measure(MathConstant constant, Style style) => Font[constant] * SizeOf(style);

    /// <summary>Puts atoms side by side, with the space between them that their classes ask for.</summary>
    private static Box SetRow(IReadOnlyList<Node> row, Style style)
    {
        Node[] atoms = [.. row.Where(node => node.IsDrawn)];
        var classes = Spacing.Classify(atoms);

        var (x, count) = (0.0, 0);
        var parts = new List<(double X, double Y, Box Box)>();
        foreach (var node in row)
        {
            if (node is StyleChange change)
            {
                style = new Style(change.Level, IsCramped: false);
            }
            else if (node is Space space)
            {
                x += space.WidthIn(style.IsScript) * (space.Shrinks ? SizeOf(style) : 1);
            }
            else
            {
                if (count > 0)
                {
                    x += Spacing.Between(classes[count - 1], classes[count], style.IsScript) * SizeOf(style);
                    if (AreInOneWord(atoms[count - 1], node, out var kerning))
                        x += kerning * SizeOf(style) - parts[^1].Box.ItalicCorrection;
                }

                var box = SetNode(node, style);
                parts.Add((x, 0, box));
                x += box.Width + box.ItalicCorrection;
                count++;
            }
        }

        var result = Box.Combine(x, parts);

        return result with
        {
            Height = Math.Max(result.Height, 0),
            Depth = Math.Max(result.Depth, 0),
            AccentPosition = parts is [var only] ? only.Box.AccentPosition : null,
        };
    }

    // upright letters side by side are a word, as in \mathrm{Var}, and as close as in a text
    private static bool AreInOneWord(Node left, Node right, out double kerning)
    {
        kerning = 0;
        if (left is not Symbol first || right is not Symbol second) return false;
        if (!IsUprightLetter(first.Character) || !IsUprightLetter(second.Character)) return false;
        kerning = Font.Kerning(first.Character, second.Character);

        return true;
    }

    private static bool IsUprightLetter(int character) => character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    private static Box SetNode(Node node, Style style) => node switch
    {
        Symbol symbol => SetGlyph(Font.Find(symbol.Character, style.ScriptLevel), symbol.Character, style, symbol),
        Number number => SetNumber(number, style),
        Words words => SetWords(words, style),
        LargeOperator sign => SetLargeOperator(sign, style),
        Group group => group.Items is [{ IsDrawn: true } only] ? SetNode(only, style) : SetRow(group.Items, style),
        FormulaInText formula => SetRow(formula.Items, style with { IsCramped = false }),
        Scripts scripts => HasLimits(scripts, style) ? SetLimits(scripts, style) : SetScripts(scripts, style),
        Fraction fraction => SetFraction(fraction, style),
        Binomial binomial => SetBinomial(binomial, style),
        Root root => SetRoot(root, style),
        Accent accent => SetAccent(accent, style),
        Line line => SetLine(line, style),
        Fenced fenced => SetFenced(fenced, style),
        SizedDelimiter delimiter => SetSizedDelimiter(delimiter),
        Boxed boxed => SetBoxed(boxed),
        Phantom phantom => SetRow(phantom.Body, style) with { Marks = [] },
        Table table => SetTable(table, style),
        _ => throw new ArgumentException($"There is no rule for {node}", nameof(node)),
    };

    private static Box SetGlyph(Glyph glyph, int character, Style style, Node source)
    {
        var size = SizeOf(style);
        var middle = glyph.AccentPosition ?? (glyph.Width + glyph.ItalicCorrection) / 2;

        return new Box(
            glyph.Width * size,
            Math.Max(glyph.Height, 0) * size,
            Math.Max(glyph.Depth, 0) * size,
            [new Mark(glyph, character, size, source.Start, source.End)])
        {
            ItalicCorrection = glyph.ItalicCorrection * size,
            AccentPosition = middle * size,
        };
    }

    private static Box SetNumber(Number number, Style style)
    {
        var (x, digits) = (0.0, new List<(double X, double Y, Box Box)>());
        foreach (var digit in number.Characters)
        {
            var box = SetGlyph(Font.Find(digit, style.ScriptLevel), digit, style, number);
            digits.Add((x, 0, box));
            x += box.Width + box.ItalicCorrection; // a 7 has one, although it is upright
        }

        var last = digits[^1].Box.ItalicCorrection;

        return Box.Combine(x - last, digits) with
        {
            ItalicCorrection = last,
            AccentPosition = digits is [var only] ? only.Box.AccentPosition : null,
        };
    }

    private static Box SetWords(Words words, Style style)
    {
        const double WordSpace = 1 / 3.0;
        const double ThinSpace = 1 / 6.0;

        var (x, letters) = (0.0, new List<(double X, double Y, Box Box)>());
        var last = ' ';
        foreach (var letter in words.Characters)
        {
            x += Font.Kerning(last, letter) * SizeOf(style);
            last = (char)letter;
            if (letter is ' ' or 0x2009)
            {
                x += (letter == ' ' ? WordSpace : ThinSpace) * SizeOf(style);
                continue;
            }

            var box = SetGlyph(Font.Find(letter, style.ScriptLevel), letter, style, words);
            letters.Add((x, 0, box));
            x += box.Width;
        }

        return Box.Combine(x, letters);
    }

    /// <summary>A bar whose lower left corner is at (x, y).</summary>
    private static (double X, double Y, Box Box) SetBar(double x, double y, double width, double height, Node source) =>
        (x, y, new Box(width, height, 0, [new Mark(width, height, source.Start, source.End)]));

    /// <summary>
    /// Whether it is a single letter or sign, which may have an accent. TeX places the scripts of one its own way.
    /// </summary>
    private static bool IsCharacter(Node node) =>
        node is Number // in 16^2 the script is on the 6 alone, and in {16}^2 it is on both
        || IsOneCharacter(node)
        || (Unwrap(node) is Accent { Body: [var only] } && IsOneCharacter(only));

    private static bool IsOneCharacter(Node node) => Unwrap(node) is Symbol or Number { Characters: [_] };

    // one atom in braces is as if it had none
    private static Node Unwrap(Node node) => node is Group { Items: [{ IsDrawn: true } only] } ? Unwrap(only) : node;
}

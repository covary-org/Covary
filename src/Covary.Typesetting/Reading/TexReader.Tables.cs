using System.Text;
using Covary.Typesetting.Fonts;

namespace Covary.Typesetting.Reading;

// brackets that grow, and what has rows and columns
internal sealed partial class TexReader
{
    private const int NoDelimiter = 0;

    private Fenced ReadFenced(int start)
    {
        var delimiters = new List<int> { ReadDelimiter(@"\left") };
        var bodies = new List<IReadOnlyList<Node>> { ReadRow() };
        while (Take(@"\middle"))
        {
            delimiters.Add(ReadDelimiter(@"\middle"));
            bodies.Add(ReadRow());
        }

        if (!Take(@"\right"))
        {
            throw IsAtEnd
                ? Error(start, @"This \left has no \right")
                : Error(_at, $@"{NextToken()} is before the \right of a \left");
        }

        delimiters.Add(ReadDelimiter(@"\right"));

        return new Fenced(delimiters, bodies);
    }

    private SizedDelimiter ReadSized(string command, double scale)
    {
        var delimiter = ReadDelimiter(command);
        if (delimiter == NoDelimiter) throw Error(_at - 1, $"{command} needs a bracket, and not a full stop");

        return new SizedDelimiter(delimiter, scale, command[^1] switch
        {
            'l' => AtomClass.Opening,
            'r' => AtomClass.Closing,
            'm' => AtomClass.Relation,
            _ => AtomClass.Ordinary,
        });
    }

    /// <summary>A bracket that the font has in many sizes, or a full stop for none.</summary>
    private int ReadDelimiter(string command)
    {
        SkipSpaces();
        if (IsAtEnd) throw Error(_at, $"The bracket after {command} is missing");

        var (start, token) = (_at, NextToken());
        _at += token.Length;
        if (token == ".") return NoDelimiter;

        if (FindSign(token) is not Symbol { Character: var character } sign || !IsBracket(sign.Class, ref character))
            throw Error(start, $"{token} is not a bracket that {command} can take");

        return character;
    }

    private static bool IsBracket(AtomClass side, ref int character)
    {
        // as in LaTeX, \left< is \left\langle
        if (character == '<') character = 0x27E8;
        else if (character == '>') character = 0x27E9;
        else if (side is not (AtomClass.Opening or AtomClass.Closing)
            && character is not ('|' or 0x2016 or '/' or (>= 0x2191 and <= 0x2195) or (>= 0x21D1 and <= 0x21D5)))
            return false;

        return MathFont.Shared.CanGrow(character);
    }

    private Node ReadEnvironment(int start)
    {
        var name = ReadName(@"\begin");
        Node node = name switch
        {
            "matrix" => ReadTable(TableFormat.Matrix(name)),
            "pmatrix" => InBrackets('(', ')', ReadTable(TableFormat.Matrix(name))),
            "bmatrix" => InBrackets('[', ']', ReadTable(TableFormat.Matrix(name))),
            "Bmatrix" => InBrackets('{', '}', ReadTable(TableFormat.Matrix(name))),
            "vmatrix" => InBrackets('|', '|', ReadTable(TableFormat.Matrix(name))),
            "Vmatrix" => InBrackets(0x2016, 0x2016, ReadTable(TableFormat.Matrix(name))),
            "smallmatrix" => ReadTable(TableFormat.SmallMatrix),
            "cases" => InBrackets('{', NoDelimiter, ReadTable(TableFormat.Cases)),
            "array" => ReadTable(ReadColumns()),
            "aligned" or "split" => ReadTable(TableFormat.Aligned(name)),
            "gathered" => ReadTable(TableFormat.Gathered),
            "align" or "align*" or "equation" or "equation*" or "gather" or "gather*" or "eqnarray" => throw Error(
                start, $@"{name} is for a whole line of a document. Use \begin{{aligned}} or \begin{{gathered}}"),
            _ => throw Error(start, $"{name} is not an environment that Covary knows"),
        };

        var end = _at;
        if (IsAtEnd) throw Error(start, $@"\begin{{{name}}} has no \end{{{name}}}");
        if (!Take(@"\end")) throw Error(end, $@"{NextToken()} is before the \end{{{name}}} of a \begin{{{name}}}");
        if (ReadName(@"\end") != name) throw Error(end, $@"This does not end \begin{{{name}}}");

        return node;

        Fenced InBrackets(int left, int right, Table table) =>
            new([left, right], [[table with { Start = start, End = _at }]]);
    }

    private string ReadName(string command)
    {
        SkipSpaces();
        var start = _at;
        if (!Take("{")) throw Error(start, $"The name after {command} is missing");
        while (!IsAtEnd && _tex[_at] != '}') _at++;
        if (IsAtEnd) throw Error(start, "This { is never closed");
        _at++;

        return _tex[(start + 1)..(_at - 1)].Trim();
    }

    // such as {cc|c}
    private TableFormat ReadColumns()
    {
        SkipSpaces();
        var start = _at;
        var columns = ReadName(@"\begin{array}");
        var (alignments, rules) = (new StringBuilder(), new List<int>());
        foreach (var column in columns.Where(column => !char.IsWhiteSpace(column)))
        {
            if (column is 'l' or 'c' or 'r') alignments.Append(column);
            else if (column == '|' && !rules.Contains(alignments.Length)) rules.Add(alignments.Length);
            else throw Error(start, $"The columns of an array are l, c and r, with | for a line, and not {columns}");
        }

        if (alignments.Length == 0) throw Error(start, "An array needs at least one column, such as {c}");

        return TableFormat.Array(alignments.ToString(), rules);
    }

    private Table ReadSubstack(string command)
    {
        SkipSpaces();
        var start = _at;
        if (!Take("{")) throw Error(_at, $"An argument of {command} is missing");
        var table = ReadTable(TableFormat.Substack);
        CloseBrace(start);

        return table;
    }

    private Table ReadTable(TableFormat format)
    {
        var lines = new List<TableRow>();
        while (true)
        {
            var rules = 0;
            while (IsNext(@"\hline"))
            {
                if (format.Name != "array") throw Error(_at, @"\hline can only be inside \begin{array}");
                Take(@"\hline");
                rules++;
            }

            // nothing after the last \\ is no row, but there can be a line at the bottom
            if (lines.Count > 0 && (IsNext(@"\end") || IsNext("}")))
            {
                if (rules > 0) lines.Add(new TableRow([], Gap: 0, rules));
                break;
            }

            var cells = new List<IReadOnlyList<Node>> { ReadRow() };
            while (IsNext("&"))
            {
                if (!format.Repeats && cells.Count == format.Alignments.Length)
                {
                    throw Error(
                        _at, $"This & begins column {cells.Count + 1}, and {format.Name} ends at {cells.Count}");
                }

                Take("&");
                cells.Add(ReadRow());
            }

            var isLast = !Take(@"\\");
            lines.Add(new TableRow(cells, isLast ? 0 : ReadGap(format), rules));
            if (isLast) break;
        }

        return new Table(lines, format);
    }

    // \\[6pt] has 6 points more than \\. The bracket has to follow at once, as a row can begin with one. Only an array
    // allows a space before it. The star of \\* keeps a page from ending there, which means nothing here
    private double ReadGap(TableFormat format)
    {
        if (!IsAtEnd && _tex[_at] == '*') _at++;
        if (format.Name == "array") SkipSpaces();
        if (IsAtEnd || _tex[_at] != '[') return 0;

        var start = _at++;
        var gap = ReadLength(']');
        if (!Take("]")) throw Error(start, "This [ is never closed");

        return gap;
    }

    private bool IsNext(string token)
    {
        SkipSpaces();

        return NextToken() == token;
    }
}

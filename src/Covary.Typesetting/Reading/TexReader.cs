using System.Text;
using Covary.Typesetting.Fonts;

namespace Covary.Typesetting.Reading;

/// <summary>
/// Reads TeX into a tree, from left to right. Each kind of thing has a method that reads it and leaves the place after
/// it, which is called recursive descent. Whatever it doesn't know is an error, and never left out.
/// </summary>
internal sealed partial class TexReader
{
    // a formula that is read by a person has perhaps five. Each level needs some of the stack, here and in the layout,
    // and a program whose stack is full cannot catch that
    private const int DeepestNesting = 50;

    private readonly string _tex;
    private int _at;
    private int _depth;
    private Alphabet _alphabet = Alphabet.Usual;

    private TexReader(string tex) => _tex = tex;

    private bool IsAtEnd => _at >= _tex.Length;

    /// <summary>The atoms of a formula, side by side.</summary>
    public static IReadOnlyList<Node> Read(string tex)
    {
        var reader = new TexReader(tex);
        var row = reader.ReadRow();
        if (!reader.IsAtEnd) throw reader.Error(reader._at, $"{reader.NextToken()} {reader.WhyNotHere()}");

        return row;
    }

    /// <summary>Reads atoms up to something that ends the row, and leaves that for the caller.</summary>
    /// <param name="end">A character that ends it beside those that always do.</param>
    private List<Node> ReadRow(char? end = null)
    {
        Descend();
        var row = new List<Node>();
        SkipSpaces();
        while (!IsAtEndOfRow() && _tex[_at] != end)
        {
            row.Add(ReadAtomWithScripts());
            SkipSpaces();

            // the dots of (1, 2, \dots) do not touch the bracket
            if (row[^1] is Symbol { IsDots: true } && IsBeforeClosingBracket())
                row.Add(new Space(3 * Mu, Shrinks: true) { Start = _at, End = _at });
        }

        _depth--;

        return row;
    }

    private bool IsBeforeClosingBracket() =>
        NextToken() is ")" or "]" or @"\}" or @"\rbrace" or @"\rbrack" or @"\rangle" or @"\rceil" or @"\rfloor"
            or @"\right" or @"\bigr" or @"\Bigr" or @"\biggr" or @"\Biggr";

    private bool IsAtEndOfRow() =>
        NextToken() is "" or "}" or "&" or @"\\" or @"\right" or @"\middle" or @"\end" or @"\hline";

    /// <summary>An atom with what is raised or lowered beside it, such as x_1^2 or f''.</summary>
    private Node ReadAtomWithScripts()
    {
        var start = _at;

        // {}^{14}C can be written without the braces, and then the script has an empty nucleus
        var nucleus = _tex[_at] is '^' or '_' or '\''
            ? new Group([]) { Start = _at, End = _at }
            : ReadAtom();
        if (!nucleus.IsDrawn) return nucleus; // a space has no scripts, so those of \,^2 are on nothing

        IReadOnlyList<Node>? subscript = null;
        List<Node>? superscript = null;
        bool? limits = null;
        var hasPrimesOnly = true;
        while (true)
        {
            var end = _at;
            SkipSpaces();
            var mark = _at;
            if (Take(@"\limits") || Take(@"\nolimits"))
            {
                if (nucleus.Class != AtomClass.Operator)
                    throw Error(mark, $"{_tex[mark.._at]} can only follow an operator, such as \\sum");
                limits = _tex[mark.._at] == @"\limits";
            }
            else if (Take("_"))
            {
                if (subscript is not null)
                    throw Error(mark, "There is a second subscript. Put braces around the first");
                subscript = ReadArgument("_");
            }
            else if (Take("^"))
            {
                // f'^2 is fine, as the prime goes into the same superscript
                if (superscript is not null && !hasPrimesOnly)
                    throw Error(mark, "There is a second superscript. Put braces around the first");
                hasPrimesOnly = false;
                superscript = [.. superscript ?? [], .. ReadArgument("^")];
            }
            else if (!IsAtEnd && _tex[_at] == '\'')
            {
                if (superscript is not null) throw Error(mark, "There is a second superscript. Put primes first");
                superscript = [ReadPrimes()];
            }
            else
            {
                _at = end;

                return subscript is null && superscript is null
                    ? nucleus
                    : new Scripts(nucleus, subscript, superscript, limits) { Start = start, End = end };
            }
        }
    }

    // two or three primes are one glyph, which has them closer together
    private Symbol ReadPrimes()
    {
        var start = _at;
        while (!IsAtEnd && _tex[_at] == '\'') _at++;
        var count = _at - start;
        if (count > 3) throw Error(start, $"There are {count} primes, and at most 3 can be drawn");

        return new Symbol(0x2031 + count, AtomClass.Ordinary) { Start = start, End = _at };
    }

    /// <summary>What a command acts on: a row in braces, or the next atom if there are none.</summary>
    private IReadOnlyList<Node> ReadArgument(string command, Alphabet? alphabet = null)
    {
        SkipSpaces();
        if (IsAtEndOfRow() || _tex[_at] is '^' or '_' or '\'')
            throw Error(_at, $"An argument of {command} is missing");

        var outer = _alphabet;
        _alphabet = alphabet ?? outer;
        IReadOnlyList<Node> argument = _tex[_at] == '{' ? ReadBraces() : ReadAlone();
        _alphabet = outer;

        return argument;
    }

    // only the first digit of a number is taken: \frac12 is a half, as in TeX
    private IReadOnlyList<Node> ReadAlone()
    {
        Descend();
        var atom = ReadAtom(isArgument: true);
        _depth--;

        return [atom];
    }

    private IReadOnlyList<Node> ReadBraces()
    {
        var start = _at;
        _at++;
        var row = ReadRow();
        CloseBrace(start);

        return row;
    }

    private void CloseBrace(int start)
    {
        if (IsAtEnd) throw Error(start, "This { is never closed");
        if (_tex[_at] != '}') throw Error(_at, $"{NextToken()} is inside a {{ that is not closed before it");
        _at++;
    }

    private Node ReadAtom(bool isArgument = false)
    {
        var start = _at;
        var node = _tex[_at] switch
        {
            '\\' => ReadCommand(),
            '{' => new Group(ReadBraces()),
            _ when !isArgument && IsPartOfNumber(_at) => ReadNumber(),
            _ => ReadCharacter(),
        };

        return node with { Start = start, End = _at };
    }

    private void Descend()
    {
        if (++_depth > DeepestNesting + 1) // the formula itself is one row, with nothing around it
            throw Error(_at, $"More than {DeepestNesting} things are nested here");
    }

    private Number ReadNumber()
    {
        var digits = new List<int>();
        while (!IsAtEnd && IsPartOfNumber(_at))
        {
            digits.Add(_tex[_at] == '.' ? '.' : InAlphabet(_tex[_at], _at));
            _at++;
        }

        return new Number(digits);
    }

    // the full stop in 3.14 and in .5 is, and the one at the end of a sentence is not
    private bool IsPartOfNumber(int i) =>
        char.IsAsciiDigit(_tex[i]) || (_tex[i] == '.' && i + 1 < _tex.Length && char.IsAsciiDigit(_tex[i + 1]));

    private Node ReadCharacter()
    {
        var start = _at;
        if (!Rune.TryGetRuneAt(_tex, _at, out var typed))
            throw Error(start, $"U+{(int)_tex[_at]:X4} is half of a character");
        _at += typed.Utf16SequenceLength;
        if (typed.Value is >= 0x80 and < 0x370 && Rune.IsLetter(typed))
            throw Error(start, $"{typed} is not a letter of formulas. Put words in \\text{{...}}");

        return typed.Value switch
        {
            '~' => InterwordSpace,
            '$' => throw Error(start, "$ is not needed around a formula. Use it only inside \\text"),
            '%' or '#' => throw Error(start, $"Write \\{typed} for the sign {typed}"),
            '"' or '`' or '@' => throw Error(start, $"{typed} means nothing in a formula. Put words in \\text{{...}}"),
            _ => InAlphabet(SymbolTable.Find(typed.Value), start),
        };
    }

    /// <summary>A sign or a letter in the alphabet that is in force.</summary>
    private Node InAlphabet(Node node, int start)
    {
        if (node is Symbol symbol) return symbol with { Character = InAlphabet(symbol.Character, start) };

        // the only other nodes that a character makes are large signs, which have one shape
        if (node is LargeOperator large && _alphabet.Convert(large.Character) is null)
            throw Error(start, $"There is no {char.ConvertFromUtf32(large.Character)} for \\{_alphabet.Command}");

        return node;
    }

    private int InAlphabet(int character, int start) => InAlphabet(character, start, _alphabet);

    private int InAlphabet(int character, int start, Alphabet alphabet)
    {
        var letter = char.ConvertFromUtf32(character);
        if (alphabet.Convert(character) is not { } converted)
            throw Error(start, $"There is no {letter} for \\{alphabet.Command}");
        if (!MathFont.Shared.Has(converted))
            throw Error(start, $"The font has no glyph for {(character < ' ' ? "" : letter + " ")}(U+{character:X4})");

        return converted;
    }

    private void SkipSpaces()
    {
        while (!IsAtEnd && char.IsWhiteSpace(_tex[_at])) _at++;
    }

    /// <summary>The next character, or the command that begins there with its backslash. It moves nothing.</summary>
    private string NextToken()
    {
        if (IsAtEnd) return "";
        if (_tex[_at] != '\\' || _at + 1 == _tex.Length) return CharacterAt(_at);

        // a command is a backslash and letters, or a backslash and one other character
        var end = _at + 1;
        while (end < _tex.Length && char.IsAsciiLetter(_tex[end])) end++;

        return end > _at + 1 ? _tex[_at..end] : @"\" + CharacterAt(end);

        // a character after U+FFFF is two chars
        string CharacterAt(int i) => _tex.Substring(i, i + 1 < _tex.Length && char.IsSurrogatePair(_tex, i) ? 2 : 1);
    }

    /// <summary>Goes past a token if it is the next one.</summary>
    private bool Take(string token)
    {
        SkipSpaces();
        if (IsAtEnd || _tex[_at] != token[0] || NextToken() != token) return false;
        _at += token.Length;

        return true;
    }

    private string WhyNotHere() => NextToken() switch
    {
        "}" => "closes a brace that was never opened",
        "&" => @"can only be inside a table, such as \begin{matrix}",
        @"\\" => @"starts a new line, which needs \begin{aligned} or another table around it",
        @"\right" => @"has no \left before it",
        @"\middle" => @"has no \left before it",
        @"\end" => @"has no \begin before it",
        _ => @"can only be inside \begin{array}",
    };

    /// <summary>The error for something at a place, with the part of the formula around it if it is long.</summary>
    private FormatException Error(int at, string message)
    {
        const int Shown = 40;
        const int Longest = 200;
        if (message.Length > Longest) message = message[..Longest] + "..."; // a name can be as long as the formula
        var (from, to) = (Math.Max(0, at - Shown), Math.Min(_tex.Length, at + Shown));
        var formula = (from > 0 ? "..." : "") + _tex[from..to] + (to < _tex.Length ? "..." : "");

        return new FormatException($"{message}, at index {at} of \"{formula}\"");
    }
}

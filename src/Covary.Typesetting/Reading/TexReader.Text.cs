using System.Text;

namespace Covary.Typesetting.Reading;

// words, which keep their spaces and are upright
internal sealed partial class TexReader
{
    private const int WordSpace = ' ';
    private const int ThinSpace = 0x2009;

    /// <summary>The words of \text, which can have formulas between dollars among them.</summary>
    private Group ReadText(string command, Alphabet alphabet)
    {
        SkipSpaces();
        var brace = _at;
        if (IsAtEnd || _tex[_at] != '{') throw Error(_at, $"Write the words of {command} in braces");
        _at++;

        var parts = new List<Node>();
        var (start, characters) = (_at, new List<int>());
        while (true)
        {
            if (IsAtEnd) throw Error(brace, "This { is never closed");

            if (_tex[_at] is '}' or '$')
            {
                if (characters.Count > 0)
                    parts.Add(new Words([.. characters], AtomClass.Ordinary) { Start = start, End = _at });
                characters.Clear();
                if (_tex[_at] == '}') break;

                parts.Add(ReadFormulaInText());
                start = _at;
            }
            else
            {
                characters.Add(ReadLetter(command, alphabet));
            }
        }

        _at++;

        return new Group(parts);
    }

    private FormulaInText ReadFormulaInText()
    {
        var start = _at;
        _at++;
        var outer = _alphabet;
        _alphabet = Alphabet.Usual;
        var row = ReadRow(end: '$');
        _alphabet = outer;
        if (IsAtEnd) throw Error(start, "This $ has no second one");
        if (_tex[_at] != '$') throw Error(_at, $"{NextToken()} is not expected between dollars");
        _at++;

        return new FormulaInText(row) { Start = start, End = _at };
    }

    private int ReadLetter(string command, Alphabet alphabet)
    {
        var start = _at;
        if (char.IsWhiteSpace(_tex[_at]))
        {
            // several spaces, or a new line, are one space
            SkipSpaces();
            return WordSpace;
        }

        // what TeX makes of two hyphens, and of the quotes of a keyboard
        foreach (var (typed, meant) in Ligatures)
        {
            if (string.CompareOrdinal(_tex, _at, typed, 0, typed.Length) != 0) continue;
            _at += typed.Length;
            return CheckLetter(meant, start, command, alphabet);
        }

        var token = NextToken();
        switch (token)
        {
            case "~" or @"\ ":
                _at += token.Length;
                return WordSpace;
            case @"\,":
                _at += token.Length;
                return ThinSpace;
            case @"\%" or @"\&" or @"\#" or @"\$" or @"\_" or @"\{" or @"\}":
                _at += token.Length;
                return CheckLetter(token[1], start, command, alphabet);
            case { Length: > 1 } or @"\" or "{" or "#" or "%" or "&" or "^" or "_":
                throw Error(start, $"{token} cannot be in {command}, which takes words, and formulas between dollars");
        }

        if (!Rune.TryGetRuneAt(_tex, _at, out var letter))
            throw Error(start, $"U+{(int)_tex[_at]:X4} is half of a character");
        _at += letter.Utf16SequenceLength;

        return CheckLetter(letter.Value, start, command, alphabet);
    }

    private static readonly (string Typed, int Meant)[] Ligatures =
    [
        ("---", 0x2014), ("--", 0x2013), ("``", 0x201C), ("''", 0x201D), ("`", 0x2018), ("'", 0x2019),
    ];

    private int CheckLetter(int letter, int start, string command, Alphabet alphabet)
    {
        // the font has bold letters and digits, and no bold signs
        var isBold = command == @"\textbf";
        if (isBold && !(letter < 0x80 && char.IsAsciiLetterOrDigit((char)letter)))
            throw Error(start, $"There is no bold {char.ConvertFromUtf32(letter)} for {command}");

        var outer = _alphabet;
        _alphabet = alphabet;
        var converted = InAlphabet(letter, start);
        _alphabet = outer;

        return converted;
    }

    /// <summary>
    /// A name such as \operatorname{Var}. It is mathematics and not text, so a space is only what \, asks for.
    /// </summary>
    private Words ReadOperatorName(string command)
    {
        var hasLimits = Take("*");
        if (!Take("{")) throw Error(_at, $"An argument of {command} is missing");

        var brace = _at - 1;
        var letters = new List<int>();
        SkipSpaces();
        while (!IsAtEnd && _tex[_at] != '}')
        {
            letters.Add(ReadLetter(command, Alphabet.Find("mathrm")!));
            SkipSpaces();
        }

        CloseBrace(brace);
        if (letters.Count == 0) throw Error(brace, $"{command} has no name");

        return new Words(letters, AtomClass.Operator, hasLimits);
    }
}

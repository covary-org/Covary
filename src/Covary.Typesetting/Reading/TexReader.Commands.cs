using System.Globalization;
using System.Text;
using Covary.Typesetting.Fonts;

namespace Covary.Typesetting.Reading;

// what begins with a backslash
internal sealed partial class TexReader
{
    // TeX measures space in mu, of which an em has 18
    private const double Mu = 1 / 18.0;

    // the space between two words
    private static readonly Space InterwordSpace = new(1 / 3.0, Shrinks: false);

    private static readonly Dictionary<string, int> Accents = new (string, int)[]
    {
        ("hat", 0x302), ("check", 0x30C), ("tilde", 0x303), ("acute", 0x301), ("grave", 0x300), ("dot", 0x307),
        ("ddot", 0x308), ("dddot", 0x20DB), ("breve", 0x306), ("bar", 0x304), ("vec", 0x20D7),
        ("mathring", 0x30A),
    }.ToDictionary();

    private static readonly Dictionary<string, int> WideAccents = new (string, int)[]
    {
        ("widehat", 0x302), ("widetilde", 0x303), ("overrightarrow", 0x20D7), ("overleftarrow", 0x20D6),
    }.ToDictionary();

    private static readonly HashSet<string> Functions =
    [
        "arccos", "arcsin", "arctan", "arg", "cos", "cosh", "cot", "coth", "csc", "deg", "dim", "exp", "hom", "ker",
        "lg", "ln", "log", "sec", "sin", "sinh", "tan", "tanh",
    ];

    // what is under these goes below them, as in the limit of a sequence
    private static readonly HashSet<string> FunctionsWithLimits =
        ["det", "gcd", "inf", "lim", "liminf", "limsup", "max", "min", "Pr", "sup"];

    // from a relation to its opposite, for \not
    private static readonly Dictionary<int, int> Opposites = new (int, int)[]
    {
        ('=', 0x2260), ('<', 0x226E), ('>', 0x226F), (0x2264, 0x2270), (0x2265, 0x2271), // < and >, or equal
        (0x2208, 0x2209), (0x2203, 0x2204), (0x2223, 0x2224), (0x2225, 0x2226), // in, exists, divides, parallel
        (0x2261, 0x2262), (0x223C, 0x2241), (0x2245, 0x2247), (0x2248, 0x2249), // equivalent, similar and so on
        (0x2282, 0x2284), (0x2283, 0x2285), (0x2286, 0x2288), (0x2287, 0x2289), // subsets
        (0x2192, 0x219B), (0x2190, 0x219A), (0x21D2, 0x21CF), (0x21D4, 0x21CE), // arrows
    }.ToDictionary();

    private Node ReadCommand()
    {
        var start = _at;
        var token = NextToken();
        if (token == @"\") throw Error(start, "Nothing follows this backslash");
        _at += token.Length;
        var name = token[1..];

        if (ReadSpace(name) is { } space) return space;
        if (SymbolTable.Find(name) is { } sign) return InAlphabet(sign, start);
        if (Alphabet.Find(name) is { } alphabet) return new Group(ReadArgument(token, alphabet));
        if (Accents.TryGetValue(name, out var accent)) return new Accent(accent, ReadArgument(token), AccentKind.Fixed);
        if (WideAccents.TryGetValue(name, out accent)) return new Accent(accent, ReadArgument(token), AccentKind.Wide);
        if (Functions.Contains(name)) return new Words(ToCharacters(name), AtomClass.Operator);
        if (FunctionsWithLimits.Contains(name))
        {
            var letters = name is "liminf" or "limsup" ? $"lim\u2009{name[3..]}" : name;
            return new Words(ToCharacters(letters), AtomClass.Operator, HasLimits: true);
        }

        return name switch
        {
            "frac" => ReadFraction(token),
            "dfrac" => ReadFraction(token, level: 0),
            "tfrac" => ReadFraction(token, level: 1),
            "cfrac" => ReadFraction(token, level: 0, hasStrut: true),
            "binom" => new Binomial(ReadArgument(token), ReadArgument(token)),
            "dbinom" => new Binomial(ReadArgument(token), ReadArgument(token), Level: 0),
            "tbinom" => new Binomial(ReadArgument(token), ReadArgument(token), Level: 1),
            "sqrt" => ReadRoot(token),

            "overline" => new Line(ReadArgument(token), IsAbove: true),
            "underline" => new Line(ReadArgument(token), IsAbove: false),
            "overbrace" => ReadBrace(token, start, 0x23DE, AccentKind.Wide),
            "underbrace" => ReadBrace(token, start, 0x23DF, AccentKind.Below),
            "overset" or "stackrel" => ReadOverset(token),
            "underset" => ReadUnderset(token),
            "boxed" => new Boxed(ReadArgument(token)),
            "phantom" => new Phantom(ReadArgument(token)),

            "left" => ReadFenced(start),
            "big" or "bigl" or "bigr" or "bigm" => ReadSized(token, scale: 1),
            "Big" or "Bigl" or "Bigr" or "Bigm" => ReadSized(token, scale: 1.5),
            "bigg" or "biggl" or "biggr" or "biggm" => ReadSized(token, scale: 2),
            "Bigg" or "Biggl" or "Biggr" or "Biggm" => ReadSized(token, scale: 2.5),

            "text" or "textrm" => ReadText(token, Alphabet.Find("mathrm")!),
            "textbf" => ReadText(token, Alphabet.Find("mathbf")!),
            "operatorname" => ReadOperatorName(token),
            "bmod" => ReadRemainder(start),
            "pmod" => ReadCongruence(token, start),
            "not" => ReadNot(token),
            "dots" => new Symbol(IsBetweenOperations() ? 0x22EF : 0x2026, AtomClass.Inner) { IsDots = true },
            "colon" => ReadColon(start),
            "implies" => ReadLongArrow(0x27F9, start),
            "impliedby" => ReadLongArrow(0x27F8, start),
            "iff" => ReadLongArrow(0x27FA, start),

            "displaystyle" => new StyleChange(0),
            "textstyle" => new StyleChange(1),
            "scriptstyle" => new StyleChange(2),
            "scriptscriptstyle" => new StyleChange(3),
            "begin" => ReadEnvironment(start),
            "substack" => ReadSubstack(token),
            "limits" or "nolimits" => throw Error(start, $@"{token} can only follow an operator, such as \sum"),
            _ => throw Error(start, $"{token} is not a command that Covary knows"),
        };
    }

    private Space? ReadSpace(string name) => name switch
    {
        "," or "thinspace" => new Space(3 * Mu, Shrinks: true),
        ":" or ">" or "medspace" => new Space(4 * Mu, Shrinks: true),
        ";" or "thickspace" => new Space(5 * Mu, Shrinks: true),
        "!" or "negthinspace" => new Space(-3 * Mu, Shrinks: true),
        " " => InterwordSpace,
        "quad" => new Space(1, Shrinks: false),
        "qquad" => new Space(2, Shrinks: false),
        "hspace" => ReadHorizontalSpace(),
        _ => null,
    };

    private Space ReadHorizontalSpace()
    {
        var start = _at;
        if (!Take("{")) throw Error(_at, @"An argument of \hspace is missing");
        var width = ReadLength('}');
        if (!Take("}")) throw Error(start, "This { is never closed");

        return new Space(width, Shrinks: false);
    }

    /// <summary>A length such as 6pt, in em. It ends before the given character.</summary>
    private double ReadLength(char end)
    {
        SkipSpaces();
        var start = _at;
        while (!IsAtEnd && _tex[_at] != end) _at++;
        var text = _tex[start.._at].Trim();

        // as in a document with letters of 10 points
        double? unit = text.Length < 3 ? null : text[^2..] switch
        {
            "em" => 1,
            "ex" => 0.431, // the height of an x
            "mu" => Mu,
            "pt" => 0.1,
            "mm" => 0.1 * 72.27 / 25.4, // an inch has 72.27 points
            "cm" => 0.1 * 72.27 / 2.54,
            _ => null,
        };
        const NumberStyles Decimal = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
            | NumberStyles.AllowTrailingWhite;
        if (unit is null || !double.TryParse(text[..^2], Decimal, CultureInfo.InvariantCulture, out var number)
            || double.IsNaN(number)) // which is parsed whatever the style
            throw Error(start, $"\"{text}\" is not a length such as 1em, 6pt or -2mu");

        // a bracket around a gap is put together from pieces, and a length of 1e9 em would need millions
        const double Longest = 100;
        if (Math.Abs(number * unit.Value) > Longest) throw Error(start, $"{text} is more than {Longest} em");

        return number * unit.Value;
    }

    private Fraction ReadFraction(string command, int? level = null, bool hasStrut = false) =>
        new(ReadArgument(command), ReadArgument(command), level, hasStrut);

    private Root ReadRoot(string command)
    {
        List<Node>? degree = null;
        var start = _at;
        if (Take("["))
        {
            degree = ReadRow(end: ']');
            if (!Take("]")) throw Error(start, "This [ is never closed");
        }

        return new Root(ReadArgument(command), degree);
    }

    // an operator that has its scripts above and below it, so that \underbrace{a + b}_{n} has n under the brace
    private Group ReadBrace(string command, int start, int brace, AccentKind kind)
    {
        var accent = new Accent(brace, ReadArgument(command), kind) { Start = start, End = _at };

        return new Group([accent], AtomClass.Operator) { HasLimits = true };
    }

    private Group ReadOverset(string command)
    {
        var above = ReadArgument(command);

        return ReadStack(command, below: null, above);
    }

    private Group ReadUnderset(string command)
    {
        var below = ReadArgument(command);

        return ReadStack(command, below, above: null);
    }

    private Group ReadStack(string command, IReadOnlyList<Node>? below, IReadOnlyList<Node>? above)
    {
        SkipSpaces();
        var start = _at;
        var nucleus = new Group(ReadArgument(command)) { Start = start, End = _at };
        var stack = new Scripts(nucleus, below, above, Limits: true);

        // = with something over it is still a relation, and + still binary. Anything else is ordinary, also a max
        var side = command == @"\stackrel" ? AtomClass.Relation : nucleus.Items.FirstOrDefault()?.Class;

        return new Group([stack], side is AtomClass.Binary or AtomClass.Relation ? side.Value : AtomClass.Ordinary);
    }

    // the mod of a mod b is a binary operation with 5 mu on both sides. The class gives 4 of them, but none in a script
    private Group ReadRemainder(int start)
    {
        var space = new Space(1 * Mu, Shrinks: true) { InScripts = 5 * Mu };

        return new Group([space, Mod(start), space], AtomClass.Binary);
    }

    // the (mod n) of a congruence, which stands well apart from it
    private Group ReadCongruence(string command, int start)
    {
        Node Bracket(int character, AtomClass side) => new Symbol(character, side) { Start = start, End = _at };

        var mod = Mod(start);
        var modulus = ReadArgument(command);

        return new Group(
        [
            new Space(18 * Mu, Shrinks: true),
            Bracket('(', AtomClass.Opening), mod, new Space(6 * Mu, Shrinks: true), .. modulus,
            Bracket(')', AtomClass.Closing),
        ]);
    }

    private Words Mod(int start) => new(ToCharacters("mod"), AtomClass.Ordinary) { Start = start, End = _at };

    private Node ReadNot(string command)
    {
        SkipSpaces();
        if (IsAtEnd) throw Error(_at, $"An argument of {command} is missing");

        var (start, token) = (_at, NextToken());
        _at += token.Length;
        if (FindSign(token) is not Symbol sign || !Opposites.TryGetValue(sign.Character, out var opposite))
            throw Error(start, $"There is no sign for {command}{token}");

        return SymbolTable.Find(opposite);
    }

    // a function f: A -> B has less space before its colon than after it, and a ratio 1 : 2 has the same
    private Group ReadColon(int start) => new(
    [
        new Space(2 * Mu, Shrinks: true),
        new Symbol(0x2236, AtomClass.Ordinary) { Start = start, End = _at },
        new Space(6 * Mu, Shrinks: true),
    ]);

    // like \Longrightarrow, with more space on both sides, as it stands between whole statements
    private Group ReadLongArrow(int arrow, int start) => new(
        [
            new Space(5 * Mu, Shrinks: true),
            new Symbol(arrow, AtomClass.Relation) { Start = start, End = _at },
            new Space(5 * Mu, Shrinks: true),
        ],
        AtomClass.Relation);

    // the dots of a + ... + b are raised, and those of a, ..., b are not. \cdots and \ldots say which
    private bool IsBetweenOperations()
    {
        var start = _at;
        SkipSpaces();
        var next = FindSign(NextToken());
        _at = start;

        return next?.Class is AtomClass.Binary or AtomClass.Relation or AtomClass.Operator;
    }

    /// <summary>What a token stands for if it is a character or the command for a sign, and otherwise null.</summary>
    private static Node? FindSign(string token) => token switch
    {
        "" => null,
        ['\\', _, ..] => SymbolTable.Find(token[1..]),
        _ => Rune.TryGetRuneAt(token, 0, out var typed) ? SymbolTable.Find(typed.Value) : null,
    };

    private static int[] ToCharacters(string letters) => [.. letters.Select(letter => (int)letter)];
}

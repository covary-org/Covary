namespace Covary.Typesetting.Reading;

/// <summary>
/// An alphabet of Unicode's mathematical letters, such as bold or script, which have codes of their own.
/// </summary>
internal sealed record Alphabet(string Command)
{
    // the first letter or digit of each range, or null if there are none
    private int? Capitals { get; init; }
    private int? SmallLetters { get; init; }
    private int? Digits { get; init; }
    private int? GreekCapitals { get; init; }
    private int? GreekLetters { get; init; }

    /// <summary>Whether signs have to be in it too, as \boldsymbol asks. The others leave a plus as it is.</summary>
    private bool IncludesSigns { get; init; }

    /// <summary>What letters are in without a command. Digits and Greek capitals are upright.</summary>
    public static Alphabet Usual { get; } = new("")
    {
        Capitals = 0x1D434,
        SmallLetters = 0x1D44E,
        Digits = '0',
        GreekCapitals = 0x391,
        GreekLetters = 0x1D6FC,
    };

    private static readonly Alphabet[] All =
    [
        new("mathrm")
        {
            Capitals = 'A', SmallLetters = 'a', Digits = '0', GreekCapitals = 0x391, GreekLetters = 0x3B1,
        },
        new("mathbf")
        {
            Capitals = 0x1D400, SmallLetters = 0x1D41A, Digits = 0x1D7CE, GreekCapitals = 0x1D6A8,
            GreekLetters = 0x1D6C2,
        },
        new("boldsymbol")
        {
            Capitals = 0x1D468, SmallLetters = 0x1D482, Digits = 0x1D7CE, GreekCapitals = 0x1D6A8,
            GreekLetters = 0x1D736, IncludesSigns = true,
        },
        new("mathbb") { Capitals = 0x1D538, SmallLetters = 0x1D552, Digits = 0x1D7D8 },
        new("mathcal") { Capitals = 0x1D49C },
        new("mathfrak") { Capitals = 0x1D504, SmallLetters = 0x1D51E },
        new("mathsf") { Capitals = 0x1D5A0, SmallLetters = 0x1D5BA, Digits = 0x1D7E2 },
    ];

    // Unicode had these letters before the rest of their alphabets, and left holes where they would have been
    private static readonly Dictionary<int, int> OlderCodes = new (int, int)[]
    {
        (0x1D455, 0x210E), // italic h
        (0x1D49D, 0x212C), (0x1D4A0, 0x2130), (0x1D4A1, 0x2131), (0x1D4A3, 0x210B), // script B, E, F, H
        (0x1D4A4, 0x2110), (0x1D4A7, 0x2112), (0x1D4A8, 0x2133), (0x1D4AD, 0x211B), // script I, L, M, R
        (0x1D506, 0x212D), (0x1D50B, 0x210C), (0x1D50C, 0x2111), (0x1D515, 0x211C), // Fraktur C, H, I, R
        (0x1D51D, 0x2128), // Fraktur Z
        (0x1D53A, 0x2102), (0x1D53F, 0x210D), (0x1D545, 0x2115), (0x1D547, 0x2119), // double-struck C, H, N, P
        (0x1D548, 0x211A), (0x1D549, 0x211D), (0x1D551, 0x2124), // double-struck Q, R, Z
    }.ToDictionary();

    // the other shapes of six letters, which follow omega and a partial sign in each Greek alphabet
    private const string OtherShapes = "\u2202\u03F5\u03D1\u03F0\u03D5\u03F1\u03D6";

    /// <summary>The alphabet of a command, which is written without its backslash.</summary>
    public static Alphabet? Find(string command)
    {
        var name = command switch
        {
            "bm" => "boldsymbol",
            "mathscr" => "mathcal", // the font has only one script alphabet
            _ => command,
        };

        return All.FirstOrDefault(alphabet => alphabet.Command == name);
    }

    /// <summary>The character in this alphabet, itself if it is a sign, or null if the alphabet lacks it.</summary>
    public int? Convert(int character)
    {
        var letter = character switch
        {
            >= 'A' and <= 'Z' => Capitals + character - 'A',
            >= 'a' and <= 'z' => SmallLetters + character - 'a',
            >= '0' and <= '9' => Digits + character - '0',
            >= 0x391 and <= 0x3A9 => GreekCapitals + character - 0x391,
            >= 0x3B1 and <= 0x3C9 => GreekLetters + character - 0x3B1,
            _ when character < 0x10000 && OtherShapes.IndexOf((char)character) is >= 0 and var i => ConvertOther(i),
            0x2207 when Command is "mathbf" or "boldsymbol" => 0x1D6C1, // nabla
            _ => IncludesSigns ? null : character,
        };

        return letter is { } code ? OlderCodes.GetValueOrDefault(code, code) : null;
    }

    // upright letters have no such order: there, the other shapes are the characters themselves
    private int? ConvertOther(int i) => GreekLetters is 0x3B1 ? OtherShapes[i] : GreekLetters + 25 + i;
}

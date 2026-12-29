using System.Globalization;

namespace Covary.Typesetting.Fonts;

/// <summary>
/// The glyphs of Latin Modern Math that formulas need, and the measurements that decide where they go. They are read
/// once, from formula-glyphs.txt, which make_font_data.py writes from the font. Lengths are in em.
/// </summary>
internal sealed class MathFont
{
    private static readonly Lazy<MathFont> Only = new(() => new MathFont());

    private readonly Dictionary<MathConstant, double> _constants = [];
    private readonly Dictionary<int, Glyph> _glyphs = []; // by their number
    private readonly Dictionary<int, int> _numberOf = []; // by character
    private readonly Dictionary<int, int[]> _small = [];
    private readonly Dictionary<int, int[]> _taller = [];
    private readonly Dictionary<int, int[]> _wider = [];
    private readonly Dictionary<int, GlyphPart[]> _tallParts = [];
    private readonly Dictionary<int, GlyphPart[]> _wideParts = [];
    private readonly Dictionary<(int, int), double> _kerning = [];

    private MathFont()
    {
        using var stream = typeof(MathFont).Assembly.GetManifestResourceStream("formula-glyphs.txt")!;
        using var reader = new StreamReader(stream);
        var parts = new List<(Dictionary<int, GlyphPart[]> Table, string[] Words)>();
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#')) continue;

            var words = line.Split(' ', count: 10); // the tenth word of a glyph is its whole outline
            switch (words[0])
            {
                case "constant":
                    // such as: AxisHeight 250. The font has a few that no rule here uses
                    if (Enum.TryParse<MathConstant>(words[1], out var constant))
                        _constants[constant] = Number(words[2]) / (words[1].Contains("Percent") ? 100.0 : 1000.0);
                    break;
                case "character": // its code, and the number of its glyph
                    var code = int.Parse(words[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    _numberOf[code] = Number(words[2]);
                    break;
                case "small": // a glyph, and those to use instead in a script and in a script of a script
                    _small[Number(words[1])] = [.. words.Skip(2).Select(Number)];
                    break;
                case "taller": // a glyph, and all its sizes from itself up
                    _taller[Number(words[1])] = [.. words.Skip(2).Select(Number)];
                    break;
                case "wider":
                    _wider[Number(words[1])] = [.. words.Skip(2).Select(Number)];
                    break;
                case "taller-parts": // a glyph, and the pieces that make it of any size
                    parts.Add((_tallParts, words));
                    break;
                case "wider-parts":
                    parts.Add((_wideParts, words));
                    break;
                case "kerning": // two letters, and how much closer they are in a word
                    _kerning[(words[1][0], words[2][0])] = Length(words[3]);
                    break;
                case "glyph":
                    AddGlyph(words);
                    break;
                default:
                    throw new InvalidDataException($"formula-glyphs.txt has an unknown line: {words[0]}");
            }
        }

        foreach (var (table, words) in parts) table[Number(words[1])] = [.. words.Skip(2).Select(ReadPart)];
    }

    /// <summary>The only font. It is read when the first formula is made.</summary>
    public static MathFont Shared => Only.Value;

    public double this[MathConstant constant] => _constants[constant];

    public bool Has(int character) => _numberOf.ContainsKey(character);

    /// <summary>
    /// The glyph for a character. In a script (level 1) and in a script of a script (level 2) it is another one, a
    /// little wider and heavier, to be read when small.
    /// </summary>
    public Glyph Find(int character, int scriptLevel = 0)
    {
        var number = _numberOf[character];
        if (scriptLevel > 0 && _small.TryGetValue(number, out var small))
            number = small[Math.Min(scriptLevel, small.Length) - 1];

        return _glyphs[number];
    }

    /// <summary>All sizes of a bracket or a large sign, from the smallest up.</summary>
    public IEnumerable<Glyph> Heights(int character) => Sizes(_taller, character);

    /// <summary>All sizes of an accent, from the narrowest up.</summary>
    public IEnumerable<Glyph> Widths(int character) => Sizes(_wider, character);

    public bool CanGrow(int character) =>
        _numberOf.TryGetValue(character, out var number) && _taller.ContainsKey(number);

    /// <summary>The pieces of a bracket of any height, from the bottom up, or null if it has no more sizes.</summary>
    public IReadOnlyList<GlyphPart>? TallParts(int character) => _tallParts.GetValueOrDefault(_numberOf[character]);

    /// <summary>The pieces of an arrow of any width, from the left.</summary>
    public IReadOnlyList<GlyphPart>? WideParts(int character) => _wideParts.GetValueOrDefault(_numberOf[character]);

    /// <summary>How much further apart two upright letters are than their widths say. It is below 0 for Va.</summary>
    public double Kerning(int first, int second) => _kerning.GetValueOrDefault((first, second));

    private IEnumerable<Glyph> Sizes(Dictionary<int, int[]> table, int character)
    {
        var number = _numberOf[character];

        return table.GetValueOrDefault(number, [number]).Select(size => _glyphs[size]);
    }

    // its number, width, italic correction and place for an accent, then its left, lowest, right and highest edge
    private void AddGlyph(string[] words)
    {
        var (left, bottom, right, top) = (Length(words[5]), Length(words[6]), Length(words[7]), Length(words[8]));
        _glyphs[Number(words[1])] = new Glyph(
            Number(words[1]), Length(words[2]), Length(words[3]), words[4] == "-" ? null : Length(words[4]),
            height: top, depth: -bottom, left, right, outline: words.Length > 9 ? words[9] : "");
    }

    // such as 2369,0,500,1495,once: a glyph, its two connectors, its length, and whether it repeats
    private GlyphPart ReadPart(string text)
    {
        var words = text.Split(',');

        return new GlyphPart(
            _glyphs[Number(words[0])], Length(words[1]), Length(words[2]), Length(words[3]), words[4] == "repeats");
    }

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static double Length(string text) => Number(text) / 1000.0;
}

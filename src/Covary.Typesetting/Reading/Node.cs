using System.Globalization;

namespace Covary.Typesetting.Reading;

/// <summary>A part of a formula as it was read. A formula is a tree of them, and a row is a list of them.</summary>
internal abstract record Node(AtomClass Class)
{
    /// <summary>The characters that it was read from are those from Start up to End.</summary>
    public int Start { get; init; }

    public int End { get; init; }

    /// <summary>
    /// False for spaces and changes of style, which are no atoms: x + y and x +\,y have the same three.
    /// </summary>
    public virtual bool IsDrawn => true;

    /// <summary>
    /// The same text for two parts that are written the same, but for spaces and braces that change nothing.
    /// </summary>
    public abstract string Spelling { get; }

    /// <summary>The rows inside it.</summary>
    public virtual IEnumerable<IReadOnlyList<Node>> Rows => [];

    public static string Spell(IEnumerable<Node>? row) =>
        string.Join(' ', (row ?? []).Where(node => node.IsDrawn).Select(node => node.Spelling));
}

/// <summary>One character, already in its alphabet: x is the italic letter U+1D465.</summary>
internal sealed record Symbol(int Character, AtomClass Class) : Node(Class)
{
    /// <summary>Whether it was \dots, whose character depends on what follows. Alone it is written alike.</summary>
    public bool IsDots { get; init; }

    public override string Spelling => IsDots ? "dots" : char.ConvertFromUtf32(Character);
}

/// <summary>A number such as 16 or 3.14. TeX has an atom for each digit, but nobody means the 6 in 16.</summary>
internal sealed record Number(IReadOnlyList<int> Characters) : Node(AtomClass.Ordinary)
{
    public override string Spelling => string.Concat(Characters.Select(char.ConvertFromUtf32));
}

/// <summary>
/// A sign such as a sum, which is larger in a formula on its own line. If it has limits, they are then above and below
/// it, as for a sum and not for an integral.
/// </summary>
internal sealed record LargeOperator(int Character, bool HasLimits) : Node(AtomClass.Operator)
{
    public override string Spelling => char.ConvertFromUtf32(Character);
}

/// <summary>Upright letters that belong together, such as sin, or the words of \text.</summary>
internal sealed record Words(IReadOnlyList<int> Characters, AtomClass Class, bool HasLimits = false) : Node(Class)
{
    public override string Spelling => $"\"{string.Concat(Characters.Select(char.ConvertFromUtf32))}\"";
}

/// <summary>Room between two things, in em. That of \, shrinks in a script, and that of \quad does not.</summary>
internal sealed record Space(double Width, bool Shrinks) : Node(AtomClass.Ordinary)
{
    /// <summary>What it is in a script instead, for the few that are different there, or null.</summary>
    public double? InScripts { get; init; }

    public double WidthIn(bool isScript) => isScript ? InScripts ?? Width : Width;

    public override bool IsDrawn => false;
    public override string Spelling => "";
}

/// <summary>\displaystyle and the others, for the rest of the row. The levels are those of a Style.</summary>
internal sealed record StyleChange(int Level) : Node(AtomClass.Ordinary)
{
    public override bool IsDrawn => false;
    public override string Spelling => "";
}

/// <summary>What is in braces, or a few atoms that act as one.</summary>
internal sealed record Group(IReadOnlyList<Node> Items, AtomClass Class = AtomClass.Ordinary) : Node(Class)
{
    /// <summary>Whether its scripts go above and below it, also inside a line of text.</summary>
    public bool HasLimits { get; init; }

    // braces around one thing change nothing, so what is in them is not there twice
    private Node? Only => Items is [{ IsDrawn: true } only] ? only : null;

    public override string Spelling => Only?.Spelling ?? $"{{{Spell(Items)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => Only?.Rows ?? [Items];
}

/// <summary>The formula between dollars in \text{if $x > 0$}.</summary>
internal sealed record FormulaInText(IReadOnlyList<Node> Items) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"${Spell(Items)}$";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Items];
}

/// <summary>
/// A nucleus with a subscript, a superscript or both. Limits is true if they go above and below it, false if beside it,
/// and null leaves that to the nucleus.
/// </summary>
internal sealed record Scripts(
    Node Nucleus, IReadOnlyList<Node>? Subscript, IReadOnlyList<Node>? Superscript, bool? Limits = null)
    : Node(Nucleus.Class)
{
    public override string Spelling => Nucleus.Spelling
        + (Subscript is null ? "" : $"_{{{Spell(Subscript)}}}")
        + (Superscript is null ? "" : $"^{{{Spell(Superscript)}}}")
        + (Limits is null ? "" : $"limits{Limits}");

    public override IEnumerable<IReadOnlyList<Node>> Rows => [[Nucleus], Subscript ?? [], Superscript ?? []];
}

/// <summary>
/// A fraction with a bar. Level is the style that \dfrac or \tfrac asks for, or null for the one around it. With a
/// strut the numerator is at least as tall as a line of text, as in \cfrac.
/// </summary>
internal sealed record Fraction(
    IReadOnlyList<Node> Numerator, IReadOnlyList<Node> Denominator, int? Level = null, bool HasStrut = false)
    : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"frac{Level}{HasStrut}{{{Spell(Numerator)}}}{{{Spell(Denominator)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Numerator, Denominator];
}

internal sealed record Binomial(IReadOnlyList<Node> Top, IReadOnlyList<Node> Bottom, int? Level = null)
    : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"binom{Level}{{{Spell(Top)}}}{{{Spell(Bottom)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Top, Bottom];
}

internal sealed record Root(IReadOnlyList<Node> Radicand, IReadOnlyList<Node>? Degree) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"sqrt[{Spell(Degree)}]{{{Spell(Radicand)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Degree ?? [], Radicand];
}

/// <summary>A sign over something, such as \hat, or a brace under it.</summary>
internal sealed record Accent(int Character, IReadOnlyList<Node> Body, AccentKind Kind) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"accent{Kind}{Character}{{{Spell(Body)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Body];
}

internal enum AccentKind
{
    /// <summary>It has one size, as \hat.</summary>
    Fixed,

    /// <summary>It is about as wide as what it is on, as \widehat.</summary>
    Wide,

    /// <summary>As wide, and below it.</summary>
    Below,
}

/// <summary>A line over or under something, as long as it is.</summary>
internal sealed record Line(IReadOnlyList<Node> Body, bool IsAbove) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"line{IsAbove}{{{Spell(Body)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Body];
}

/// <summary>
/// What stands between \left and \right, with brackets that grow with it. There is one more bracket than there are
/// rows, as each \middle has a row on both sides. A bracket of 0 is a full stop, which draws nothing.
/// </summary>
internal sealed record Fenced(IReadOnlyList<int> Delimiters, IReadOnlyList<IReadOnlyList<Node>> Bodies)
    : Node(AtomClass.Inner)
{
    public override string Spelling =>
        $"left{string.Join(',', Delimiters)}{{{string.Join('|', Bodies.Select(body => Spell(body)))}}}";

    public override IEnumerable<IReadOnlyList<Node>> Rows => Bodies;
}

/// <summary>A bracket of a given size: \big( has a scale of 1, \Big( of 1.5, \bigg( of 2 and \Bigg( of 2.5.</summary>
internal sealed record SizedDelimiter(int Character, double Scale, AtomClass Class) : Node(Class)
{
    public override string Spelling =>
        string.Create(CultureInfo.InvariantCulture, $"big{Scale}{char.ConvertFromUtf32(Character)}");
}

/// <summary>A formula with a frame around it.</summary>
internal sealed record Boxed(IReadOnlyList<Node> Body) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"boxed{{{Spell(Body)}}}";
    public override IEnumerable<IReadOnlyList<Node>> Rows => [Body];
}

/// <summary>The room that something takes, with nothing in it.</summary>
internal sealed record Phantom(IReadOnlyList<Node> Body) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"phantom{{{Spell(Body)}}}";
}

/// <summary>The rows and columns of a matrix, of cases or of aligned lines.</summary>
internal sealed record Table(IReadOnlyList<TableRow> Lines, TableFormat Format) : Node(AtomClass.Ordinary)
{
    public override string Spelling => $"{Format.Name}{Format.Alignments}{{{string.Join(@"\\", Lines.Select(Spell))}}}";

    public override IEnumerable<IReadOnlyList<Node>> Rows => Lines.SelectMany(line => line.Cells);

    private static string Spell(TableRow line) => string.Join('&', line.Cells.Select(cell => Spell(cell)));
}

/// <summary>
/// The cells of a row, the extra room below it that \\[1em] asks for, and how many lines are drawn above it. The last
/// row can be only lines, without cells.
/// </summary>
internal sealed record TableRow(IReadOnlyList<IReadOnlyList<Node>> Cells, double Gap, int RulesAbove);

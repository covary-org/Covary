namespace Covary.Typesetting.Layout;

/// <summary>
/// What TeX calls a style: how large something is, and how much room it gets. The TeXbook writes the levels as D, T, S
/// and SS, with a prime for a cramped one.
/// </summary>
/// <param name="Level">0 for a line of its own, 1 in a line of text, 2 in a script, 3 in a script of a script.</param>
/// <param name="IsCramped">Whether superscripts stay lower, as under a bar or a root.</param>
internal readonly record struct Style(int Level, bool IsCramped)
{
    public static Style Display => new(0, false);
    public static Style Text => new(1, false);

    public bool IsDisplay => Level == 0;
    public bool IsScript => Level >= 2;

    /// <summary>Which of the font's shapes for scripts it takes: 0 for none.</summary>
    public int ScriptLevel => Math.Max(Level - 1, 0);

    public Style Cramped => this with { IsCramped = true };
    public Style Superscript => this with { Level = Level < 2 ? 2 : 3 };
    public Style Subscript => Superscript.Cramped;

    // a fraction in a display has parts as large as text, and one in text has parts as small as scripts
    public Style Numerator => this with { Level = Math.Min(Level + 1, 3) };
    public Style Denominator => Numerator.Cramped;
}

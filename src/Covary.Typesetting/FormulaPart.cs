using Covary.Typesetting.Reading;

namespace Covary.Typesetting;

/// <summary>
/// A part of a formula, such as one term of a sum: the TeX that it was written as, and what is drawn for it.
/// </summary>
public sealed class FormulaPart
{
    private readonly Formula _formula;
    private readonly IReadOnlyList<Node> _nodes;

    /// <summary>The nodes are one or more neighbours in the same row.</summary>
    internal FormulaPart(Formula formula, IReadOnlyList<Node> nodes)
    {
        (_formula, _nodes) = (formula, nodes);
        (Start, End) = (nodes[0].Start, nodes[^1].End);
    }

    /// <summary>The characters from Start to End of the formula.</summary>
    public string Tex => _formula.Tex[Start..End];

    /// <summary>Where it begins in the TeX of the formula.</summary>
    public int Start { get; }

    /// <summary>The index after its last character in the TeX of the formula.</summary>
    public int End { get; }

    /// <summary>What is drawn for it. They are the same objects as in the marks of the formula.</summary>
    public IReadOnlyList<Mark> Marks =>
        field ??= [.. _formula.Marks.Where(mark => mark.Start >= Start && mark.End <= End)];

    /// <summary>
    /// Whether the two are written the same, but for spaces and braces that change nothing, and for two names of one
    /// character, such as \le and \leq. They can be parts of different formulas.
    /// </summary>
    public bool IsWrittenLike(FormulaPart other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Node.Spell(_nodes) == Node.Spell(other._nodes);
    }
}

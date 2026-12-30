using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// What a piece counts as when several things turn into others: each goes to its own kind if it can. Where one side
/// has a kind that the other lacks, the first of those here finds a partner first.
/// </summary>
internal enum Kind
{
    /// <summary>A shape with an inside, whether that is filled or not, or a round spot.</summary>
    Closed,

    /// <summary>A line with two ends. An arrow is one, and its head is a part of it.</summary>
    Line,

    /// <summary>Letters.</summary>
    Words,

    /// <summary>The lines of a plane, which are one thing.</summary>
    Grid,
}

internal static class Kinds
{
    public static Kind KindOf(Piece piece) => piece switch
    {
        { Family: not 0 } => Kind.Grid,
        Silhouette => Kind.Words,
        Line { IsAroundFill: false } => Kind.Line,
        _ => Kind.Closed,
    };
}

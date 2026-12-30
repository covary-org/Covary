using Covary.Typesetting.Reading;
using static Covary.Typesetting.Reading.AtomClass;

namespace Covary.Typesetting.Layout;

/// <summary>The space between two atoms, which depends only on their classes: more round = than round +.</summary>
internal static class Spacing
{
    // The TeXbook, page 170: 1 is a thin space, 2 a medium one and 3 a thick one. TeX has brackets round those that are
    // left out in scripts, and here they are below 0. The pairs with x cannot happen, as + is then a sign
    private const int x = 0;

    private static readonly int[][] Table =
    [
        // Ordinary, Operator, Binary, Relation, Opening, Closing, Punctuation, Inner on the right
        [0, 1, -2, -3, 0, 0, 0, -1], // Ordinary on the left
        [1, 1, x, -3, 0, 0, 0, -1], // Operator
        [-2, -2, x, x, -2, x, x, -2], // Binary
        [-3, -3, x, 0, -3, 0, 0, -3], // Relation
        [0, 0, x, 0, 0, 0, 0, 0], // Opening
        [0, 1, -2, -3, 0, 0, 0, -1], // Closing
        [-1, -1, x, -1, -1, -1, -1, -1], // Punctuation
        [-1, 1, -2, -3, -1, 0, -1, -1], // Inner
    ];

    // 3, 4 and 5 mu, of which an em has 18
    private static readonly double[] Widths = [0, 3 / 18.0, 4 / 18.0, 5 / 18.0];

    /// <summary>In em of the size around it.</summary>
    public static double Between(AtomClass left, AtomClass right, bool isScript)
    {
        var space = Table[(int)left][(int)right];

        return space < 0 && isScript ? 0 : Widths[Math.Abs(space)];
    }

    /// <summary>
    /// The classes of atoms side by side. A binary operation needs something on both sides, so the minus of -b, of
    /// (-b) and of a = -b becomes an ordinary sign, with no space after it. These are rules 5 and 6 of appendix G.
    /// </summary>
    public static AtomClass[] Classify(IReadOnlyList<Node> atoms)
    {
        AtomClass[] classes = [.. atoms.Select(atom => atom.Class)];
        for (var i = 0; i < classes.Length; i++)
        {
            var hasLeft = i > 0 && classes[i - 1] is not (Binary or Operator or Relation or Opening or Punctuation);
            if (classes[i] == Binary && !hasLeft) classes[i] = Ordinary;

            var isEnd = classes[i] is Relation or Closing or Punctuation;
            if (isEnd && i > 0 && classes[i - 1] == Binary) classes[i - 1] = Ordinary;
        }

        if (classes is [.., Binary]) classes[^1] = Ordinary;

        return classes;
    }
}

using Covary.Animate.Drawing;

namespace Covary.Animate.Morphing;

/// <summary>
/// One of several copies of a piece that lie on top of each other at one end of the way. There they look like one: for
/// colours that one can see through, five layers would be five times as strong.
/// </summary>
/// <param name="Count">How many there are.</param>
/// <param name="IsMain">Whether it is the one that is always there. The others fade in as they come apart.</param>
internal readonly record struct OverlappingCopy(int Count, bool IsMain)
{
    // this part of the way. If all were there from the start, the edges of a line would be harder than those of one
    private const double PartToSeparate = 0.3;

    /// <summary>The piece as this copy of it.</summary>
    /// <param name="piece">What all of them look like together.</param>
    /// <param name="distance">The fraction of the way that they have come from where they are one.</param>
    public Piece Of(Piece piece, double distance)
    {
        if (Count == 1 || piece.Opacity == 0) return piece;
        var (others, isMain) = (Count - 1, IsMain);
        var shown = Math.Clamp(distance / PartToSeparate, 0, 1);

        return piece.WithOpacities(opacity =>
        {
            // layers let through the product of what each lets through. So all of them are 1 - (1 - a)^n, which has to
            // be the opacity of the one. The main copy has what the others do not have yet
            var together = opacity * piece.Opacity;
            var other = shown * (1 - Math.Pow(1 - together, 1.0 / (others + 1)));
            var main = other == 1 ? 1 : 1 - (1 - together) / Math.Pow(1 - other, others);

            return (isMain ? main : other) / piece.Opacity;
        });
    }
}

using Covary.Animate.Geometry;

namespace Covary.Animate.Lettering;

/// <summary>
/// One letter of the font. A line of text is 1 high here, and the letter starts at x = 0. The middle of the line is at
/// y = 0, which is also the middle of a capital letter.
/// </summary>
/// <param name="Width">How far to the right the next letter starts.</param>
/// <param name="Outline">Its edge, which has no lines for a space.</param>
internal sealed record Letter(double Width, Outline Outline);

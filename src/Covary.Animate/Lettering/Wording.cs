using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Morphing;

namespace Covary.Animate.Lettering;

/// <summary>
/// What a text says, as pieces in which a line is 1 high and (0, 0) is where it is held. While it changes to something
/// else, there are some of both.
/// </summary>
/// <param name="Words">What it says or, while it changes, what it said before.</param>
/// <param name="Pieces">They have no colour of their own yet.</param>
/// <param name="Box">The room that it takes. On the way to other words it goes from the one to the other.</param>
internal sealed record Wording(string Words, IReadOnlyList<Silhouette> Pieces, Box Box)
{
    /// <summary>Throws if a letter has no outline, or if the anchor is Inside.</summary>
    public static Wording Of(string text, Side? anchor, Font font = Font.Regular)
    {
        var typesetting = Typesetting.Set(text, anchor, font);
        var silhouette = new Silhouette(typesetting.Letters, typesetting.Box, Similarity.Identity, SceneColor.Ink)
        {
            WordOf = typesetting.WordOf,
            Words = text,
        };

        return new Wording(text, [silhouette], typesetting.Box);
    }

    /// <summary>A fraction of the way to other words, with the letters that go where.</summary>
    public Wording Toward(Wording other, Morph morph, double fraction)
    {
        // it widens before the new letters come, and narrows once the old ones are gone. So a frame has all in it
        var box = new Box(
            Lerp(Box.Left, other.Box.Left, isOutwards: other.Box.Left < Box.Left),
            Lerp(Box.Bottom, other.Box.Bottom, isOutwards: other.Box.Bottom < Box.Bottom),
            Lerp(Box.Right, other.Box.Right, isOutwards: other.Box.Right > Box.Right),
            Lerp(Box.Top, other.Box.Top, isOutwards: other.Box.Top > Box.Top));

        return new Wording(
            Words,
            [
                // letters that go along with another one are off their place, and the box is not
                .. morph.At(Pieces, other.Pieces, fraction).Select(it => (Silhouette)it.Piece).Select(it => it with
                {
                    Parts = [.. it.Parts.Select(part => part.MoveBy(it.Place.Center))],
                    Place = Similarity.Identity,
                    Box = box,
                }),
            ],
            box);

        double Lerp(double from, double to, bool isOutwards)
        {
            var part = isOutwards ? 1 - FadeAcross.BeforeComing(fraction) : FadeAcross.BeforeComing(1 - fraction);

            return double.Lerp(from, to, part);
        }
    }
}

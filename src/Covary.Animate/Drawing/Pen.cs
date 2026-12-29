using Covary.Animate.Geometry;

namespace Covary.Animate.Drawing;

/// <summary>
/// Draws a piece bit by bit, as by hand: lines from their start, and a fill last. Letters come one after the other.
/// </summary>
internal static class Pen
{
    // how many letters are on their way at once. With one, each would flash by in a long text
    private const int LettersAtOnce = 5;

    // in 1080ths of the picture's height. Thinner than any other line, as it is only there on the way
    private const double LetterLineWidth = 2;

    // for the line around a letter, which is straight between points. It is gone before anybody can count them
    private const int StepsPerCurve = 12;

    /// <summary>What there is of a piece when a fraction of it is drawn, from 0 to 1.</summary>
    public static IEnumerable<Piece> FirstPart(Piece piece, double fraction)
    {
        if (fraction == 1) return [piece];

        return piece switch
        {
            Line line => [line with { Points = FirstPart(line.Points, fraction) }],
            Area { Outline: { } outline } area =>
            [
                area with { Outline = null, Opacity = area.Opacity * PartOfFill(fraction) },
                new Line(FirstPart(area.ClosedLine, fraction), outline)
                {
                    Opacity = area.Opacity,
                    IsInFront = area.IsInFront,
                },
            ],

            Area { IsInsideLine: true } inside => [inside with { Opacity = inside.Opacity * PartOfFill(fraction) }],
            Silhouette silhouette => FirstPart(silhouette, fraction),

            // there is no line to follow, so it fades in
            _ => [piece with { Opacity = piece.Opacity * fraction }],
        };
    }

    /// <summary>
    /// The same for lines that belong together, such as those of a graph with a gap in it: one after the other, with
    /// the same speed.
    /// </summary>
    public static IEnumerable<Piece> FirstPartInTurn(IReadOnlyList<Piece> pieces, double fraction)
    {
        double[] lengths = [.. pieces.Select(piece => piece is Line line ? Polyline.Length(line.Points) : 0)];
        var left = fraction * lengths.Sum();
        foreach (var (piece, length) in pieces.Zip(lengths))
        {
            if (left <= 0) yield break;
            foreach (var part in FirstPart(piece, Math.Min(1, left / length))) yield return part;
            left -= length;
        }
    }

    private static IEnumerable<Piece> FirstPart(Silhouette silhouette, double fraction)
    {
        // the first letter starts at 0, and the last one is finished at 1. Those that other pieces have are waited for
        var (parts, whole) = (silhouette.Parts, silhouette.InWhole);
        var count = whole?.Count ?? parts.Count;
        var atOnce = Math.Min(LettersAtOnce, count);
        var reached = fraction * (count - 1 + atOnce);

        var finished = parts.TakeWhile((_, k) => reached - NumberOf(k) >= atOnce).ToArray();
        if (finished.Length > 0) yield return silhouette with { Parts = finished, Words = null };

        for (var k = finished.Length; k < parts.Count && NumberOf(k) < reached; k++)
        {
            var letter = silhouette with { Parts = [parts[k]], Words = null };
            foreach (var piece in FirstPartOfOne(letter, (reached - NumberOf(k)) / atOnce)) yield return piece;
        }

        int NumberOf(int part) => whole?.Numbers[part] ?? part;
    }

    /// <summary>Goes round it in the first half, and in the second the line turns into the fill.</summary>
    private static IEnumerable<Piece> FirstPartOfOne(Silhouette letter, double fraction)
    {
        var filled = PartOfFill(fraction);
        if (filled > 0) yield return letter with { Opacity = letter.Opacity * filled };

        var stroke = new Stroke(letter.Color, LetterLineWidth);
        foreach (var line in letter.Parts[0].Map(letter.Place.Map).ToPolylines(StepsPerCurve))
        {
            var drawn = new Line(FirstPart(line, Math.Min(1, 2 * fraction)), stroke);
            yield return drawn with { Opacity = letter.Opacity * (1 - filled), IsInFront = letter.IsInFront };
        }
    }

    // a fill waits until the line around it is halfway
    private static double PartOfFill(double fraction) => Math.Max(0, 2 * fraction - 1);

    private static IReadOnlyList<Point> FirstPart(IReadOnlyList<Point> points, double fraction) =>
        Polyline.FirstPart(points, fraction * Polyline.Length(points));
}

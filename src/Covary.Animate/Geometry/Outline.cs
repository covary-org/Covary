namespace Covary.Animate.Geometry;

/// <summary>
/// The edge of a shape that can have curves and holes, such as a letter: closed lines, each of curves that go on where
/// the one before ended. A line around a hole goes round the other way, which is how one sees that it is a hole.
/// </summary>
internal sealed record Outline(IReadOnlyList<IReadOnlyList<Bezier>> Lines)
{
    public Outline Map(Func<Point, Point> map) =>
        new([.. Lines.Select(line => (IReadOnlyList<Bezier>)[.. line.Select(curve => curve.Map(map))])]);

    /// <summary>Its lines as points joined by straight pieces, of which a curve gets this many.</summary>
    public IEnumerable<Point[]> ToPolylines(int stepsPerCurve) => Lines.Select(line => (Point[])
    [
        line[0].From,
        .. line.SelectMany(curve => curve.IsStraight
            ? [curve.To]
            : Enumerable.Range(1, stepsPerCurve).Select(i => curve.At((double)i / stepsPerCurve))),
    ]);
}

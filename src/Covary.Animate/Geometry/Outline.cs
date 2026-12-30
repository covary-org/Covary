namespace Covary.Animate.Geometry;

/// <summary>
/// The edge of a shape that can have curves and holes, such as a letter: closed lines, each of curves that go on where
/// the one before ended. A line around a hole goes round the other way, which is how one sees that it is a hole.
/// </summary>
/// <param name="Lines">The closed lines, before the offset.</param>
/// <param name="Offset">
/// How far all of it has been moved. A letter that comes up many times shares its lines, so a text costs little until
/// it is drawn.
/// </param>
internal sealed record Outline(IReadOnlyList<IReadOnlyList<Bezier>> Lines, Point Offset = default)
{
    public Outline MoveBy(Point offset) => this with { Offset = Offset + offset };

    public Outline Map(Func<Point, Point> map) => new(
        [.. Lines.Select(line => (IReadOnlyList<Bezier>)[.. line.Select(
            curve => curve.Map(point => map(point + Offset)))])]);

    /// <summary>Its lines as points joined by straight pieces, of which a curve gets this many.</summary>
    public IEnumerable<Point[]> ToPolylines(int stepsPerCurve) => Lines.Select(line => (Point[])
    [
        line[0].From + Offset,
        .. line
            .SelectMany(curve => curve.IsStraight
                ? [curve.To]
                : Enumerable.Range(1, stepsPerCurve).Select(i => curve.At((double)i / stepsPerCurve)))
            .Select(point => point + Offset),
    ]);
}

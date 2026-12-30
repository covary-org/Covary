namespace Covary.Typesetting.Layout;

/// <summary>
/// Marks that have been put together, and the room that they take. It has a point on the baseline at its left end, from
/// where the marks are measured. The height goes up from there, and the depth down. A layout is boxes in boxes, and a
/// box knows nothing of what is around it.
/// </summary>
internal sealed record Box(double Width, double Height, double Depth, IReadOnlyList<Mark> Marks)
{
    /// <summary>How far the top of a slanted letter leans out over the width.</summary>
    public double ItalicCorrection { get; init; }

    /// <summary>Where the middle of an accent goes, if there is one letter in it.</summary>
    public double? AccentPosition { get; init; }

    /// <summary>Room with nothing in it.</summary>
    public static Box Empty(double width) => new(width, 0, 0, []);

    public Box Raise(double by) => this with
    {
        Height = Height + by,
        Depth = Depth - by,
        Marks = [.. Marks.Select(mark => mark.MoveBy(0, by))],
    };

    /// <summary>Puts boxes at these places in a new one, which is as high and as deep as they need.</summary>
    public static Box Combine(double width, params IReadOnlyCollection<(double X, double Y, Box Box)> parts) => new(
        width,
        parts.Select(part => part.Y + part.Box.Height).DefaultIfEmpty().Max(),
        parts.Select(part => part.Box.Depth - part.Y).DefaultIfEmpty().Max(),
        [.. parts.SelectMany(part => part.Box.Marks.Select(mark => mark.MoveBy(part.X, part.Y)))]);
}

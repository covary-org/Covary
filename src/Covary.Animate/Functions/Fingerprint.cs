using Covary.Animate.Drawing;
using Covary.Animate.Graphs;

namespace Covary.Animate.Functions;

/// <summary>
/// A number that stands for something a function gave, so that two answers can be compared without keeping either. Two
/// that differ have the same one by chance about once in four billion times.
/// </summary>
internal struct Fingerprint
{
    // places are compared to this many decimals of a unit, which is far below anything that can be seen. Rounding can
    // differ below that if a function adds up numbers side by side, in another order each time
    private const int Decimals = 9;

    private HashCode _hash;

    public readonly int Value => _hash.ToHashCode();

    public void Add(double value) => _hash.Add(Math.Round(value, Decimals));

    public void Add(Point point)
    {
        Add(point.X);
        Add(point.Y);
    }

    /// <summary>The value of any property, in a theme if it is a colour.</summary>
    public void Add(object? value, Theme theme)
    {
        switch (value)
        {
            case double number: Add(number); break;
            case Point point: Add(point); break;
            case Limits limits: Add((limits.Min, limits.Max)); break;
            case SceneColor color: Add((SceneColor?)color, theme); break;
            default: _hash.Add(value); break;
        }
    }

    /// <summary>
    /// All that one can see of a piece in a theme. Its opacity as a whole is always 1 before it is drawn.
    /// </summary>
    public void Add(Piece piece, Theme theme)
    {
        _hash.Add(piece.GetType());
        switch (piece)
        {
            case Line line:
                Add(line.Points);
                _hash.Add(line.HeadSize);
                Add(line.Stroke, theme);
                break;
            case Area area:
                Add(area.Corners);
                Add(area.Fill, theme);
                Add(area.Outline, theme);
                break;
            case Disc disc:
                Add(disc.Center);
                Add(disc.Radius);
                Add(disc.Color, theme);
                break;
            case Silhouette silhouette:
                // the shapes of the letters follow from the words
                Add(silhouette.Extent);
                _hash.Add(silhouette.Words);
                Add(silhouette.Color, theme);
                break;
            default:
                throw new NotSupportedException($"There is no fingerprint for a {piece.GetType().Name}");
        }
    }

    private void Add(Stroke? stroke, Theme theme)
    {
        Add(stroke?.Color, theme);
        _hash.Add((stroke?.Width, stroke?.Gaps));
    }

    private void Add(SceneColor? color, Theme theme)
    {
        if (color?.In(theme) is not var (rgb, opacity)) return;
        _hash.Add((rgb.R, rgb.G, rgb.B));
        Add(opacity);
    }

    private void Add(IReadOnlyList<Point> points)
    {
        _hash.Add(points.Count);
        foreach (var point in points) Add(point);
    }
}

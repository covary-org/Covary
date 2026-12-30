using Covary.Animate.Geometry;
using Covary.Animate.Placing;
using Covary.Numerics;

namespace Covary.Animate.Graphs;

/// <summary>
/// From where to where a function is drawn. If the script gives no end, it is the edge of the canvas.
/// </summary>
internal sealed class Domain
{
    private readonly FlatCoordinates _canvas;
    private readonly double? _from;
    private readonly double? _to;

    /// <summary>Throws if it goes backwards, or if it needs an edge and the canvas has none.</summary>
    public Domain(FlatCoordinates canvas, double? from, double? to)
    {
        if (from is { } first) ValueChecks.CheckFinite(first, nameof(from));
        if (to is { } last) ValueChecks.CheckFinite(last, nameof(to));

        (_canvas, _from, _to) = (canvas, from, to);
        var (start, end) = Ends;
        if (start >= end)
            throw new ArgumentException($"It goes from {start} to {end}, but has to go upwards", nameof(from));
    }

    /// <summary>As they are now, as the limits of axes can change.</summary>
    public (double From, double To) Ends => (_from ?? Edges.Min, _to ?? Edges.Max);

    private (double Min, double Max) Edges => _canvas.LimitsOfX ?? throw new InvalidOperationException(
        $"The {_canvas.Description} goes on for ever, so a function on it needs both ends. Give it from: and to:");

    /// <summary>For a copy on another canvas, which may be the same.</summary>
    public Domain On(FlatCoordinates canvas) => new(canvas, _from, _to);

    /// <summary>
    /// The part of it that can be seen on axes, so that close up all points are there. If none can, it is the whole,
    /// which still has a place.
    /// </summary>
    /// <param name="placement">Where the thing is on the canvas.</param>
    /// <param name="origin">The point of the function that is (0, 0) to the thing.</param>
    public (double From, double To) FindVisible(FreePlacement placement, Point origin)
    {
        var (from, to) = Ends;
        if (_canvas is not Axes { X: var x, Y: var y }) return (from, to);

        var toCanvas = placement.ToCanvas;
        var seen = Box.Around(
            [.. new Box(x.Min, y.Min, x.Max, y.Max).Corners.Select(corner => toCanvas.MapBack(corner) + origin)]);
        var (first, last) = (Math.Max(from, seen.Left), Math.Min(to, seen.Right));

        return first < last ? (first, last) : (from, to);
    }
}

using Covary.Plots.Layout.Axes;

namespace Covary.Plots.Marks;

/// <summary>Lines of equal height over a rectangle, like those on a map of hills.</summary>
internal sealed record Contours(AxisRange X, AxisRange Y, ContourLine[] Lines) : RectangleMark(X, Y)
{
    public override bool IsFilled => false;
}

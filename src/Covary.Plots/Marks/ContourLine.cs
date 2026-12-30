using Covary.Plots.Layout.Axes;

namespace Covary.Plots.Marks;

/// <summary>
/// The places with one height, as short straight pieces in no special order. LabelAt is null if every piece is too
/// near the edge to have a label.
/// </summary>
internal sealed record ContourLine(Tick Level, List<ContourPiece> Pieces, (double X, double Y)? LabelAt);

internal readonly record struct ContourPiece((double X, double Y) From, (double X, double Y) To);

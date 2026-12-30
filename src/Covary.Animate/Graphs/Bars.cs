using Covary.Animate.Shapes;
using Covary.Animate.Staging;

namespace Covary.Animate.Graphs;

/// <summary>
/// The bars of a chart, from left to right. Each is a <see cref="Bar"/> with a colour and a height of its own, so one
/// can be lit up, labelled or bound to a Number.
/// </summary>
public sealed class Bars : Group
{
    private readonly Bar[] _members;

    internal Bars(ICanvas canvas, Bar[] members) : base(canvas, members) => _members = members;

    private Bars(ICanvas canvas, Bar[] members, Point middle) : base(canvas, members, middle) => _members = members;

    public new IReadOnlyList<Bar> Members => _members.AsReadOnly();

    /// <summary>One of the bars, counted from 0.</summary>
    public new Bar this[int index] => Members[index];

    /// <summary>The foot of the bars, in the middle between the first and the last.</summary>
    internal override Point GrowsFrom => (_members[0].GrowsFrom + _members[^1].GrowsFrom) / 2;

    /// <summary>
    /// Goes to other heights, one for each bar. Throws if there are more or fewer, or if one is not finite.
    /// </summary>
    public Animation ChangeTo(ReadOnlySpan<double> heights)
    {
        if (heights.Length != _members.Length)
        {
            throw new ArgumentException(
                $"There are {_members.Length} bars, but {heights.Length} heights", nameof(heights));
        }

        for (var i = 0; i < heights.Length; i++)
            Numerics.ValueChecks.CheckFinite(heights[i], $"{nameof(heights)}[{i}]");
        var all = heights.ToArray();

        return MakeChange(nameof(ChangeTo), timing =>
        {
            foreach (var (bar, height) in _members.Zip(all)) bar.ChangeHeight(height, timing);
        });
    }

    internal override Drawable CopyShape(Copier copier) =>
        new Bars(copier.CopyOrSame(Canvas), [.. _members.Select(copier.CopyOrSame)], Origin);
}

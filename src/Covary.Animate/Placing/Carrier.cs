using Covary.Animate.Geometry;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// A group, as its members see it: it takes them along when it moves, turns or grows. Until then it changes nothing,
/// so things can be grouped while they are on the scene.
/// </summary>
/// <param name="placement">Where the group is.</param>
/// <param name="origin">Where its middle was on the canvas when the group was made.</param>
internal sealed class Carrier(FreePlacement placement, Point origin)
{
    public Point Origin => origin;

    /// <summary>Takes the places of members to the canvas.</summary>
    public Similarity ToCanvas => placement.ToCanvas.After(Similarity.MoveBy(-origin));

    /// <summary>Takes them straight to the scene, if the group is kept beside something.</summary>
    public Similarity? Kept => placement.Kept?.After(Similarity.MoveBy(-origin));

    public bool IsKept => placement.IsKept;

    /// <summary>Where the group is, for messages.</summary>
    public string Description => placement.Description;

    public bool IsPinned => placement.IsPinned;

    public void KeepStill(Timing timing) => placement.KeepStill(timing);
}

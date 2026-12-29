using Covary.Animate.Geometry;

namespace Covary.Animate.Placing;

/// <summary>
/// A group, as its members see it: it takes them along when it moves, turns or grows. Until then it changes nothing,
/// so things can be grouped while they are on the scene.
/// </summary>
/// <param name="placement">Where the group is.</param>
/// <param name="origin">Where its middle was on the canvas when the group was made.</param>
/// <param name="keepsShape">
/// Whether its members stay in their places to each other when their plane is stretched or bent, as the letters of a
/// text do. Others go where their own points of the plane go.
/// </param>
internal sealed class Carrier(FreePlacement placement, Point origin, bool keepsShape = false)
{
    public FreePlacement Placement => placement;

    public Point Origin => origin;

    /// <summary>Takes the places of members to the canvas.</summary>
    public Similarity ToCanvas => placement.ToCanvas.After(Similarity.MoveBy(-origin));

    /// <summary>
    /// Takes them straight to the scene, if the group is kept beside something, or keeps its shape on a canvas that
    /// does not. Otherwise null.
    /// </summary>
    public Similarity? ToScene => (placement.ToScene
        ?? (keepsShape && !placement.IsOnSimilarCanvas ? placement.OnScene.Map(Similarity.Identity) : null))
        ?.After(Similarity.MoveBy(-origin));
}

using Covary.Animate.Following;
using Covary.Animate.Geometry;

namespace Covary.Animate.Placing;

/// <summary>
/// The place of a thing that follows others. It is worked out on the scene, where one sees the others, so it is right
/// however they got there. Nothing but they can move it.
/// </summary>
internal sealed class FollowingPlacement(ICanvas canvas, IFollowedPlace place) : Placement
{
    public override double Angle => 0;

    public override double Scale => 1;

    public override Mapping OnScene => Similarity.MoveBy(place.Middle);

    public override Mapping OnCanvas => new Mapping(canvas.FromScene, 1 / canvas.Unit).After(OnScene);

    public override bool IsPinned => false;

    public override IReadOnlyList<Drawable> Followed => place.Followed;

    public override string Description => place.Description;

    public override FreePlacement Free => throw new InvalidOperationException(
        $"This shape lies {Description} and follows, so it has no place or size of its own to change. To take it "
        + "elsewhere, make another shape there and use TurnInto");
}

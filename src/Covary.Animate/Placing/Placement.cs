using Covary.Animate.Geometry;

namespace Covary.Animate.Placing;

/// <summary>
/// Where a thing is. The thing keeps its points around its middle, which is (0, 0) to them, and this alone says where
/// they are on its canvas and on the scene. Words that are held at a side keep them around the middle of that side.
/// Either it has a place of its own, or it follows other things.
/// </summary>
internal abstract class Placement
{
    /// <summary>Its middle as one sees it, in the coordinates of its canvas.</summary>
    public virtual Point Center => OnCanvas.Map((0, 0));

    /// <summary>Its middle as one sees it, in units of the scene.</summary>
    public virtual Point CenterOnScene => OnScene.Map((0, 0));

    public abstract double Angle { get; }

    public abstract double Scale { get; }

    /// <summary>Takes the points of the thing to its canvas, as it is now.</summary>
    public abstract Mapping OnCanvas { get; }

    /// <summary>Takes the points of the thing to the scene, as it is now.</summary>
    public abstract Mapping OnScene { get; }

    /// <summary>Whether it, or something it is on or in, keeps its place on the picture.</summary>
    public abstract bool IsPinned { get; }

    /// <summary>The things that it follows. There are none if it has a place of its own.</summary>
    public abstract IReadOnlyList<Drawable> Followed { get; }

    /// <summary>For messages, such as at (1, 2).</summary>
    public abstract string Description { get; }

    /// <summary>This one, to be changed. Throws if the thing follows others.</summary>
    public abstract FreePlacement Free { get; }
}

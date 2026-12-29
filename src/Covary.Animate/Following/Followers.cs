using Covary.Animate.Staging;

namespace Covary.Animate.Following;

/// <summary>Whether anything goes by where a thing is, such as an arrow to it or a word beside it.</summary>
internal sealed class Followers(Drawable drawable)
{
    /// <summary>
    /// Whether there are any, of the thing or of something in it or on it. They can be seen even if the thing cannot.
    /// </summary>
    public bool Any { get; private set; }

    /// <summary>Notes that there is one from now on. Throws if that cannot be.</summary>
    /// <param name="stage">The one that the follower is on.</param>
    public void Add(Stage stage)
    {
        CheckCanHave(stage);

        // one that a function makes is gone after the picture
        if (stage.Clock.IsDrawing) return;
        foreach (var it in drawable.Contents.Leaves.SelectMany(leaf => leaf.Surroundings.Carriers))
            it.Followers.Any = true;
    }

    /// <summary>Throws unless something on this stage, or its camera, can go by where the thing is now.</summary>
    public void CheckCanHave(Stage stage)
    {
        if (drawable.Stage != stage)
            throw new ArgumentException($"The {drawable.Description} belongs to another scene");

        if (stage.Cast.DescribeSuccessor(drawable, stage.Clock.Now) is { } successor)
            throw new InvalidOperationException($"The {drawable.Description} {successor}");

        drawable.CheckLimits();
    }
}

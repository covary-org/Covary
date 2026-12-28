namespace Covary.Animate.Following;

/// <summary>
/// A place on the scene that is worked out from other things each time it is read, at the time of the clock. Nothing is
/// kept, so it needs no change of its own when they move.
/// </summary>
internal interface IFollowedPlace
{
    /// <summary>In units of the scene.</summary>
    Point Middle { get; }

    /// <summary>The things that it is worked out from.</summary>
    IReadOnlyList<Drawable> Followed { get; }

    /// <summary>For messages, such as around the Dot at (1, 2).</summary>
    string Description { get; }
}

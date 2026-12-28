using Covary.Animate.Following;
using Covary.Animate.Geometry;
using Covary.Animate.Timeline;

namespace Covary.Animate.Placing;

/// <summary>
/// What a thing goes along with: the group that it is in, or what it is kept beside. Its own center, angle and scale
/// are counted from there. If it has neither, that is its canvas.
/// </summary>
internal sealed class Attachment(Properties properties, Clock clock)
{
    // null as long as it is not beside anything
    private readonly Track<Beside?> _beside =
        properties.Add<Beside?>("NextTo", null, (from, to, t) => t > 0 ? to : from);

    private Carrier? _group;

    // the last change that goes to a fixed place on the canvas
    private Timing? _lastFixed;

    /// <summary>What it is kept beside, or null.</summary>
    public Beside? Beside => _beside.Now;

    /// <summary>Whether it, or a group that it is in, is kept beside something.</summary>
    public bool IsKept => Beside is not null || _group?.Placement.Attachment.IsKept == true;

    /// <summary>Whether what it goes along with keeps its place on the picture.</summary>
    public bool IsPinned => Beside?.IsPinned ?? _group?.Placement.IsPinned == true;

    /// <summary>Where it is kept, for messages. Null if neither it nor its group is beside anything.</summary>
    public string? Description =>
        Beside?.Description ?? (IsKept ? $"in a group {_group!.Placement.Description}" : null);

    /// <summary>
    /// Takes places in it to the canvas. What is beside something goes where that goes, and not with its own group.
    /// </summary>
    public Similarity ToCanvas => Beside is { } place
        ? Similarity.ScaleAbout((0, 0), place.Growth)
        : _group?.ToCanvas ?? Similarity.Identity;

    /// <summary>
    /// Takes them straight to the scene, if it is kept beside something. The canvas may be bent, or pressed flat, and
    /// has no say in it.
    /// </summary>
    public Similarity? ToScene => Beside is { } place ? place.ToScene : _group?.ToScene;

    /// <summary>Puts it in a group, which has to stand still until the thing is where it was told to go.</summary>
    public void Join(Carrier group)
    {
        _group = group;
        if (_lastFixed is { } timing) group.Placement.KeepStill(timing);
    }

    /// <summary>Puts it beside something from now on. Check that it can be with CheckIsFree.</summary>
    public void KeepBeside(Beside place) => _beside.Now = place;

    /// <summary>The same for something that has just been made.</summary>
    public void StartBeside(Beside place) => _beside.StartAt(place);

    /// <summary>Throws if it moves, turns or grows in that time, or if it is told to later on.</summary>
    public void KeepStill(Timing timing) => _group?.Placement.KeepStill(timing);

    /// <summary>
    /// For a change to a place on the canvas. If the group moved in that time, the thing would end somewhere else.
    /// </summary>
    public void KeepStillForFixedPlace(Timing timing)
    {
        if (Beside is null) KeepStill(timing);
        if (_lastFixed is not { } last || timing.End > last.End) _lastFixed = timing;
    }

    /// <summary>
    /// ToCanvas as it is when a change starts. Until then the group can no longer be told to change, as that would make
    /// this wrong. From then on it can, and takes the thing along while that changes.
    /// </summary>
    public Similarity ToCanvasBefore(Timing timing)
    {
        KeepStill(Timing.Jump(timing.Start));

        return clock.At(timing.Start, () => ToCanvas);
    }

    /// <summary>Throws if it is still on its way to a fixed place, and so cannot be put beside something.</summary>
    public void CheckIsFree(Beside place)
    {
        if (_lastFixed is { } later && later.End > clock.Reached)
        {
            throw new InvalidOperationException(
                $"It has been told to go to a fixed place {later}, so it cannot be kept {place.Description} now");
        }
    }

    /// <summary>
    /// Throws if it cannot go to a fixed place. What it is beside may move until then, and it would end somewhere else.
    /// </summary>
    public void CheckIsNotKept()
    {
        if (IsKept)
        {
            throw new InvalidOperationException(
                $"This is kept {Description}, so it cannot go to a fixed place. MoveBy changes how it stands there");
        }
    }
}

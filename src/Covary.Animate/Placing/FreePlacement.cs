using System.Globalization;
using Covary.Animate.Following;
using Covary.Animate.Geometry;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Placing;

/// <summary>
/// The place of a thing that has its own. Its center, angle and scale take it to its canvas, or to the inside of its
/// group if it is in one, and nothing else moves a thing. If it is kept beside another, they say how it stands there.
/// </summary>
internal sealed class FreePlacement(ICanvas canvas, Properties properties, Point center) : Placement
{
    // far below anything that can be seen, and far above rounding
    private const double Tolerance = 1e-9;

    private readonly Track<Point> _center =
        properties.Add(nameof(Center), center, Point.Lerp, Point.CheckFlat);

    private readonly Track<double> _angle =
        properties.Add(nameof(Angle), 0.0, double.Lerp, ValueChecks.CheckFinite);

    private readonly Track<double> _scale =
        properties.Add(nameof(Scale), 1.0, double.Lerp, ValueChecks.CheckPositive);

    // there is nothing in between, so it changes at once
    private readonly Track<bool> _isPinned =
        properties.Add("Pinned", false, (from, to, t) => t > 0 ? to : from);

    // null as long as it is not beside anything
    private readonly Track<Beside?> _beside =
        properties.Add<Beside?>("NextTo", null, (from, to, t) => t > 0 ? to : from);

    private Carrier? _carrier;

    // where a function puts it, which its center goes on from. Null for anything but a Live
    private Func<Point>? _home;
    private Func<string> _nameOfLive = () => "";

    // the last change that goes to a fixed place on the canvas
    private Timing? _lastFixed;

    public override double Angle => ToCanvas.Angle;

    public override double Scale => ToCanvas.Scale;

    /// <summary>Whether it was pinned itself.</summary>
    public bool Pinned
    {
        get => _isPinned.Now;
        set => _isPinned.Now = value && Beside is { } place ? throw CannotBePinned(place) : value;
    }

    public override bool IsPinned =>
        Beside?.IsPinned ?? (Pinned || canvas.IsPinned || _carrier?.IsPinned == true);

    /// <summary>What it is kept beside, or null.</summary>
    public Beside? Beside => _beside.Now;

    /// <summary>Whether it, or a group that it is in, is kept beside something.</summary>
    public bool IsKept => Beside is not null || _carrier?.IsKept == true;

    /// <summary>
    /// Takes the thing straight to the scene, if it is kept beside something. Its canvas may be bent, or pressed flat,
    /// and has no say in it.
    /// </summary>
    public Similarity? Kept => (Beside is { } place ? place.ToScene : _carrier?.Kept)?.After(Own);

    /// <summary>
    /// The same as OnCanvas, which can be undone. For a thing that is kept beside another, only the angle and the scale
    /// count.
    /// </summary>
    public Similarity ToCanvas => CarrierMap.After(Own);

    public override Mapping OnCanvas => Kept is { } kept
        ? new Mapping(canvas.FromScene, 1 / canvas.OnScene.Scale).After(kept)
        : ToCanvas;

    public override Mapping OnScene
    {
        get
        {
            if (Kept is { } kept) return kept;

            var onScene = canvas.OnScene.After(ToCanvas);

            // the camera is to change nothing here, so it is undone in advance. The canvas has done so if it is pinned
            return IsPinned && !canvas.IsPinned ? ((Mapping)canvas.Stage.Camera.FromPicture).After(onScene) : onScene;
        }
    }

    public override IReadOnlyList<Drawable> Followed => Beside is { } place ? [place.Target] : [];

    // the center of something on a plane that is bent cannot be told
    public override string Description =>
        Beside?.Description
        ?? (IsKept
            ? $"in a group {_carrier!.Description}"
            : string.Create(CultureInfo.InvariantCulture, $"at ({Center.X:0.##}, {Center.Y:0.##})"));

    public override FreePlacement Free => this;

    /// <summary>Its center, angle and scale without those of its group.</summary>
    public Similarity Own => new(Home + _center.Now, _angle.Now, _scale.Now);

    /// <summary>Whether it has been moved, turned, grown, pinned or put beside something since it was made.</summary>
    public bool HasChanged => (_center.Now, _angle.Now, _scale.Now, Pinned, Beside) != ((0, 0), 0, 1, false, null);

    /// <summary>Where it has to be on the canvas to look the same without its group.</summary>
    public Similarity Alone => Beside is null ? new Similarity(Center, Angle, Scale) : Own;

    // what is beside something stands there, wherever its function puts it
    private Point Home => Beside is null && _home is { } find ? find() : (0, 0);

    // what is beside something goes where that goes, and not with its own group
    private Similarity CarrierMap => Beside is { } place
        ? Similarity.ScaleAbout((0, 0), place.Growth)
        : _carrier?.ToCanvas ?? Similarity.Identity;

    /// <summary>The point of the thing that one sees at a point of the scene. Throws if there is not one.</summary>
    public Point FromScene(Point point)
    {
        if (Kept is { } kept) return kept.MapBack(point);

        var onScene = IsPinned && !canvas.IsPinned ? canvas.Stage.Camera.ToPicture.Map(point) : point;

        return ToCanvas.MapBack(canvas.FromScene(onScene));
    }

    /// <summary>Puts its middle where one then sees it, also in a group that has moved, turned or grown.</summary>
    public void SetCenter(Point center)
    {
        CheckNotKept();
        if (properties.Changing is { } timing) KeepHomeStill(timing);
        Set(_center, CarrierMap.MapBack(center) - Home);
    }

    /// <summary>The angle and the scale are set as one sees them, too.</summary>
    public void SetAngle(double angle) => Set(_angle, angle - CarrierMap.Angle);

    public void SetScale(double scale) => Set(_scale, scale / CarrierMap.Scale);

    /// <summary>
    /// Leaves the angle and the scale as they are. This counts as a change of both, so nothing else can change them at
    /// the same time.
    /// </summary>
    public void KeepAngleAndScale()
    {
        Set(_angle, _angle.Now);
        Set(_scale, _scale.Now);
    }

    public void MoveTo(Point center, Timing timing) => properties.Change(() => SetCenter(center), timing);

    public void MoveBy(Point offset, Timing timing)
    {
        var own = CarrierBefore(timing).MapBackArrow(offset);
        _center.Change((from, fraction) => from + fraction * own, timing);
    }

    /// <summary>Rotates about a point of the canvas, or about the middle, which then stays free to move.</summary>
    public void Rotate(double angle, Point? about, Timing timing)
    {
        _angle.Change((from, fraction) => from + fraction * angle, timing);
        if (about is { } point)
        {
            var pivot = FixedPoint(point, timing);
            _center.Change((from, fraction) => pivot + (from - pivot).Rotated(fraction * angle), timing);
        }
    }

    /// <summary>Scales about a point of the canvas, or about the middle, which then stays free to move.</summary>
    public void ScaleBy(double factor, Point? about, Timing timing)
    {
        _scale.Change((from, fraction) => from * double.Lerp(1, factor, fraction), timing);
        if (about is { } point)
        {
            var pivot = FixedPoint(point, timing);
            _center.Change((from, fraction) => pivot + double.Lerp(1, factor, fraction) * (from - pivot), timing);
        }
    }

    /// <summary>Puts it in a group, where it stays where it is until the group moves.</summary>
    public void Join(Carrier carrier)
    {
        _carrier = carrier;
        if (_lastFixed is { } timing) carrier.KeepStill(timing);
    }

    /// <summary>
    /// For a Live, which is where its function puts it until something moves it. Its center then says how far it is
    /// from there.
    /// </summary>
    /// <param name="home">Where the function puts it now.</param>
    /// <param name="name">For messages.</param>
    public void StartFrom(Func<Point> home, Func<string> name) => (_home, _nameOfLive) = (home, name);

    /// <summary>Puts it beside something from now on. It can move away from there, and keeps that distance.</summary>
    public void KeepBeside(Beside place)
    {
        if (Pinned) throw CannotBePinned(place);
        if (_lastFixed is { } later && later.End > canvas.Stage.Clock.Reached)
        {
            throw new InvalidOperationException(
                $"It has been told to go to a fixed place {later}, so it cannot be kept {place.Description} now");
        }

        _center.Now = (0, 0);
        _beside.Now = place;
    }

    /// <summary>The same for something that has just been made.</summary>
    public void StartBeside(Beside place)
    {
        canvas.Stage.Memory.Forget(); // in a function that draws, somebody may have asked where it was before
        _center.StartAt((0, 0));
        _beside.StartAt(place);
    }

    /// <summary>Throws if it moves, turns or grows in that time, or if it is told to later on.</summary>
    public void KeepStill(Timing timing)
    {
        _center.KeepStill(timing);
        _angle.KeepStill(timing);
        _scale.KeepStill(timing);
        _carrier?.KeepStill(timing);
    }

    /// <summary>For a copy that has just been made.</summary>
    public void StartAt(Similarity place, bool isPinned)
    {
        _center.StartAt(place.Center - Home);
        _angle.StartAt(place.Angle);
        _scale.StartAt(place.Scale);
        _isPinned.StartAt(isPinned);
    }

    private void Set<T>(Track<T> track, T value)
    {
        if (properties.Changing is { } timing) KeepCarrierStill(timing);
        track.Now = value;
    }

    /// <summary>
    /// For a change to a place on the canvas. If the group moved in that time, the thing would end somewhere else.
    /// </summary>
    private void KeepCarrierStill(Timing timing)
    {
        if (Beside is null) _carrier?.KeepStill(timing);
        if (_lastFixed is not { } last || timing.End > last.End) _lastFixed = timing;
    }

    // what it is beside may move until then, and the thing would end somewhere else
    private void CheckNotKept()
    {
        if (IsKept)
        {
            throw new InvalidOperationException(
                $"This is kept {(Beside is { } place ? place.Description : Description)}, so it cannot go to a fixed "
                + "place. MoveBy changes how it stands there");
        }
    }

    private static InvalidOperationException CannotBePinned(Beside place) =>
        new($"What is kept {place.Description} goes with that, so it cannot be pinned. Pin what it is beside");

    private Point FixedPoint(Point point, Timing timing)
    {
        KeepCarrierStill(timing);
        KeepHomeStill(timing);

        return canvas.Stage.Clock.At(timing.Start, () =>
        {
            CheckNotKept();

            return CarrierMap.MapBack(point) - Home;
        });
    }

    /// <summary>
    /// The same for the function that says where a Live is. Nobody knows beforehand what that will give, so it is
    /// checked as soon as the change is over.
    /// </summary>
    private void KeepHomeStill(Timing timing)
    {
        if (_home is null) return;

        canvas.Stage.CheckWhenReached(timing.End, () =>
        {
            var (before, after) = (HomeAt(timing.Start), HomeAt(timing.End));
            if ((after - before).Length <= Tolerance) return;

            throw new InvalidOperationException(
                $"The {_nameOfLive()} goes to a fixed place {timing}, but its function takes it from ({before.X:0.##}, "
                + $"{before.Y:0.##}) to ({after.X:0.##}, {after.Y:0.##}) meanwhile, so it would end somewhere else. "
                + "MoveBy goes along with that");
        });

        Point HomeAt(Moment time) => canvas.Stage.Clock.At(time, () => Home);
    }

    /// <summary>
    /// The group as it is when a change starts. Until then it can no longer be told to change, as that would make this
    /// wrong. From then on it can, and takes the thing along while that changes.
    /// </summary>
    private Similarity CarrierBefore(Timing timing)
    {
        _carrier?.KeepStill(Timing.Jump(timing.Start));

        return canvas.Stage.Clock.At(timing.Start, () => CarrierMap);
    }
}

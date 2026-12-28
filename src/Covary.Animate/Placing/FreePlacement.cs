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
    private readonly Track<Point> _center =
        properties.Add(nameof(Center), center, Point.Lerp, Point.CheckFlat);

    private readonly Track<double> _angle =
        properties.Add(nameof(Angle), 0.0, double.Lerp, ValueChecks.CheckFinite);

    private readonly Track<double> _scale =
        properties.Add(nameof(Scale), 1.0, double.Lerp, ValueChecks.CheckPositive);

    private readonly Track<bool> _isPinned = properties.AddSwitch(nameof(Pinned), false);

    // null for anything but a Live
    private LiveOrigin? _origin;

    /// <summary>The group that it is in, or what it is kept beside.</summary>
    public Attachment Attachment { get; } = new(properties, canvas.Stage.Clock);

    // each of the three is worked out without the other two, so that a change that goes by one leaves those free
    public override Point Center =>
        Attachment.ToScene is null ? Attachment.ToCanvas.Map(Origin + _center.Now) : base.Center;

    public override double Angle => Attachment.Angle + _angle.Now;

    public override double Scale => Attachment.Scale * _scale.Now;

    /// <summary>Whether it was pinned itself.</summary>
    public bool Pinned
    {
        get => _isPinned.Now;
        set => _isPinned.Now = value && Attachment.Beside is { } place ? throw CannotBePinned(place) : value;
    }

    public override bool IsPinned =>
        (Attachment.Beside is null && (Pinned || canvas.IsPinned)) || Attachment.IsPinned;

    /// <summary>
    /// The same as OnCanvas, which can be undone. For a thing that is kept beside another, only the angle and the scale
    /// count.
    /// </summary>
    public Similarity ToCanvas => Attachment.ToCanvas.After(Own);

    /// <summary>The same as OnScene if the thing is kept beside something, and otherwise null.</summary>
    public Similarity? ToScene => Attachment.ToScene?.After(Own);

    public override Mapping OnCanvas => ToScene is { } toScene
        ? new Mapping(canvas.FromScene, 1 / canvas.OnScene.Scale).After(toScene)
        : ToCanvas;

    public override Mapping OnScene
    {
        get
        {
            if (ToScene is { } toScene) return toScene;

            var onScene = canvas.OnScene.After(ToCanvas);

            // the camera is to change nothing here, so it is undone in advance. The canvas has done so if it is pinned
            return IsPinned && !canvas.IsPinned ? ((Mapping)canvas.Stage.Camera.FromPicture).After(onScene) : onScene;
        }
    }

    public override IReadOnlyList<Drawable> Followed => Attachment.Beside is { } place ? [place.Target] : [];

    // the center comes last, as nobody can tell that of something that is kept beside another on a bent plane
    public override string Description => Attachment.Description
        ?? string.Create(CultureInfo.InvariantCulture, $"at ({Center.X:0.##}, {Center.Y:0.##})");

    public override FreePlacement Free => this;

    /// <summary>Its center, angle and scale without those of its group.</summary>
    public Similarity Own => new(Origin + _center.Now, _angle.Now, _scale.Now);

    /// <summary>Whether it has been moved, turned, grown, pinned or put beside something since it was made.</summary>
    public bool HasChanged
    {
        get
        {
            // At is not noted as a read. No place is worked out from this, and it can change at the same moment
            var now = canvas.Stage.Clock.Now;

            return (_center.At(now), _angle.At(now), _scale.At(now)) != ((0, 0), 0, 1)
                || Pinned || Attachment.Beside is not null;
        }
    }

    /// <summary>Where it has to be on the canvas to look the same without its group.</summary>
    public Similarity Alone => Attachment.Beside is null ? new Similarity(Center, Angle, Scale) : Own;

    // where its center is counted from. What is beside something stands there, wherever its function puts it
    private Point Origin => Attachment.Beside is null && _origin is { } origin ? origin.Now : (0, 0);

    /// <summary>The point of the thing that one sees at a point of the scene. Throws if there is not one.</summary>
    public Point FromScene(Point point)
    {
        if (ToScene is { } toScene) return toScene.MapBack(point);

        var onScene = IsPinned && !canvas.IsPinned ? canvas.Stage.Camera.ToPicture.Map(point) : point;

        return ToCanvas.MapBack(canvas.FromScene(onScene));
    }

    /// <summary>Puts its middle where one then sees it, also in a group that has moved, turned or grown.</summary>
    public void SetCenter(Point center)
    {
        Attachment.CheckIsNotKept();
        if (properties.Changing is { } timing) _origin?.KeepStill(timing);
        Set(_center, Attachment.ToCanvas.MapBack(center) - Origin);
    }

    /// <summary>The angle and the scale are set as one sees them, too.</summary>
    public void SetAngle(double angle)
    {
        // what is beside something stands upright, and may still grow with that
        if (Attachment.Beside is null) Set(_angle, angle - Attachment.Angle);
        else _angle.Now = angle;
    }

    public void SetScale(double scale) => Set(_scale, scale / Attachment.Scale);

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
        var own = Attachment.MapBackArrow(offset, timing);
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

    /// <summary>
    /// For a Live, which is where its function puts it until something moves it. Its center then says how far it is
    /// from there.
    /// </summary>
    public void StartFrom(LiveOrigin origin) => _origin = origin;

    /// <summary>Puts it beside something from now on. It can move away from there, and keeps that distance.</summary>
    public void KeepBeside(Beside place)
    {
        if (Pinned) throw CannotBePinned(place);
        Attachment.CheckIsFree(place);

        _center.Now = (0, 0);
        Attachment.KeepBeside(place);
    }

    /// <summary>The same for something that has just been made.</summary>
    public void StartBeside(Beside place)
    {
        canvas.Stage.Memory.Forget(); // in a function that draws, somebody may have asked where it was before
        _center.StartAt((0, 0));
        Attachment.StartBeside(place);
    }

    /// <summary>Throws if it moves, turns or grows in that time, or if it is told to later on.</summary>
    public void KeepStill(Timing timing)
    {
        _center.KeepStill(timing);
        _angle.KeepStill(timing);
        _scale.KeepStill(timing);
        Attachment.KeepStill(timing);
    }

    /// <summary>The same if it only must not grow.</summary>
    public void KeepScaleStill(Timing timing)
    {
        _scale.KeepStill(timing);
        Attachment.KeepScaleStill(timing);
    }

    /// <summary>
    /// For a copy that has just been made of something that is beside another: it is as large and as far off as that,
    /// also if the original has grown with a group that the copy is not in.
    /// </summary>
    public void StartAsLargeAs(FreePlacement original)
    {
        if (Attachment.Beside is not { } place || Attachment.Scale == original.Attachment.Scale) return;

        var growth = original.Attachment.Scale / Attachment.Scale;
        place.StretchGap(growth);
        StartAt(Similarity.ScaleAbout((0, 0), growth).After(Own), Pinned);
    }

    /// <summary>For a copy that has just been made.</summary>
    public void StartAt(Similarity place, bool isPinned)
    {
        _center.StartAt(place.Center - Origin);
        _angle.StartAt(place.Angle);
        _scale.StartAt(place.Scale);
        _isPinned.StartAt(isPinned);
    }

    private void Set<T>(Track<T> track, T value)
    {
        if (properties.Changing is { } timing) Attachment.KeepStillForFixedPlace(timing);
        track.Now = value;
    }

    /// <summary>A point of the canvas, as the center sees it, for a change that needs it to stay where it is.</summary>
    private Point FixedPoint(Point point, Timing timing)
    {
        Attachment.KeepStillForFixedPlace(timing);
        _origin?.KeepStill(timing);

        return canvas.Stage.Clock.Hold(timing, () =>
        {
            Attachment.CheckIsNotKept();

            return Attachment.ToCanvas.MapBack(point) - Origin;
        });
    }

    private static InvalidOperationException CannotBePinned(Beside place) =>
        new($"What is kept {place.Description} goes with that, so it cannot be pinned. Pin what it is beside");
}

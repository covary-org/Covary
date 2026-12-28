using System.Globalization;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Geometry;

/// <summary>
/// The place of a thing that has its own. Its center, angle and scale take it to its canvas, or to the inside of its
/// group if it is in one, and nothing else moves a thing.
/// </summary>
internal sealed class FreePlacement(ICanvas canvas, Properties properties, Point center) : Placement
{
    private readonly Track<Point> _center =
        properties.Add(nameof(Center), center, Point.Lerp, Point.CheckFlat);

    private readonly Track<double> _angle =
        properties.Add(nameof(Angle), 0.0, double.Lerp, ValueChecks.CheckFinite);

    private readonly Track<double> _scale =
        properties.Add(nameof(Scale), 1.0, double.Lerp, ValueChecks.CheckPositive);

    // there is nothing in between, so it changes at once
    private readonly Track<bool> _isPinned =
        properties.Add("Pinned", false, (from, to, t) => t > 0 ? to : from);

    private Carrier? _carrier;

    // the last change that goes to a fixed place on the canvas
    private Timing? _lastFixed;

    public override double Angle => ToCanvas.Angle;

    public override double Scale => ToCanvas.Scale;

    /// <summary>Whether it was pinned itself.</summary>
    public bool Pinned { get => _isPinned.Now; set => _isPinned.Now = value; }

    public override bool IsPinned => Pinned || canvas.IsPinned || _carrier?.IsPinned == true;

    /// <summary>The same as OnCanvas, which can be undone.</summary>
    public Similarity ToCanvas => CarrierMap.After(Own);

    public override Mapping OnCanvas => ToCanvas;

    public override Mapping OnScene
    {
        get
        {
            var onScene = canvas.OnScene.After(ToCanvas);

            // the camera is to change nothing here, so it is undone in advance. The canvas has done so if it is pinned
            return IsPinned && !canvas.IsPinned ? ((Mapping)canvas.Stage.Camera.FromPicture).After(onScene) : onScene;
        }
    }

    public override string Description =>
        string.Create(CultureInfo.InvariantCulture, $"at ({Center.X:0.##}, {Center.Y:0.##})");

    public override FreePlacement Free => this;

    /// <summary>Its center, angle and scale without those of its group.</summary>
    public Similarity Own => new(_center.Now, _angle.Now, _scale.Now);

    private Similarity CarrierMap => _carrier?.ToCanvas ?? Similarity.Identity;

    /// <summary>The point of the thing that one sees at a point of the scene. Throws if there is not one.</summary>
    public Point FromScene(Point point)
    {
        var onScene = IsPinned && !canvas.IsPinned ? canvas.Stage.Camera.ToPicture.Map(point) : point;

        return ToCanvas.MapBack(canvas.FromScene(onScene));
    }

    /// <summary>Puts its middle where one then sees it, also in a group that has moved, turned or grown.</summary>
    public void SetCenter(Point center) => Set(_center, CarrierMap.MapBack(center));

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
        _center.StartAt(place.Center);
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
        _carrier?.KeepStill(timing);
        if (_lastFixed is not { } last || timing.End > last.End) _lastFixed = timing;
    }

    private Point FixedPoint(Point point, Timing timing)
    {
        KeepCarrierStill(timing);

        return CarrierBefore(timing).MapBack(point);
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

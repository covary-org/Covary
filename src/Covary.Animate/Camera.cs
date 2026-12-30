using Covary.Animate.Functions;
using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>Which part of the scene is seen. The height follows from the width and the shape of the picture.</summary>
public sealed class Camera
{
    private readonly Stage _stage;
    private readonly Properties _properties;
    private readonly double _fullWidth;
    private readonly double _heightPerWidth;
    private readonly Track<Point> _center;
    private readonly Track<double> _width;

    internal Camera(Stage stage, double width, double height)
    {
        _properties = new Properties(nameof(Camera), stage.Clock, stage.Memory);
        _stage = stage;
        _fullWidth = width;
        _heightPerWidth = height / width;
        _center = _properties.Add(nameof(Center), new Point(0, 0), Point.Lerp, Point.CheckFinite);
        _width = _properties.Add(nameof(Width), width, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>
    /// The point of the scene in the middle of the picture. With a Number x, <c>Center = (x, 0)</c> reads x once, and
    /// Bind goes on reading it.
    /// </summary>
    public Point Center
    {
        get => _center.Now;
        set
        {
            value.CheckIsOn(canvas: null, nameof(Center));
            _center.Now = value;
        }
    }

    /// <summary>
    /// How many units fit across the picture. Lines keep their width when it changes, and words and dots do not.
    /// Throws unless it is above 0.
    /// </summary>
    public double Width { get => _width.Now; set => _width.Now = value; }

    /// <summary>How many times larger things are than with the whole scene in view.</summary>
    internal double Zoom => _fullWidth / Width;

    /// <summary>
    /// Takes the scene to the picture, which has the size of the whole scene and (0, 0) in the middle. This is the last
    /// thing that happens to a point.
    /// </summary>
    internal Similarity ToPicture => new(-Zoom * Center, 0, Zoom);

    /// <summary>The other way round.</summary>
    internal Similarity FromPicture => new(Center, 0, 1 / Zoom);

    /// <summary>The part of the scene that is seen.</summary>
    internal Box View
    {
        get
        {
            var corner = new Point(Width, Width * _heightPerWidth) / 2;

            return Box.Around([Center - corner, Center + corner]);
        }
    }

    /// <summary>Goes to a point of the scene, and to a width above 0 in units of the scene.</summary>
    public Animation ZoomTo(Point center, double width)
    {
        Point.CheckFinite(center, nameof(center));
        center.CheckIsOn(canvas: null, nameof(center));
        ValueChecks.CheckPositive(width, nameof(width));

        return _stage.Animator.Make("Camera.ZoomTo", timing => GoTo(center, width, timing));
    }

    /// <summary>
    /// Goes to where a thing fills the picture together with its labels, with at least this much room on each side, in
    /// units of the scene. If the thing moves in the same Play, that is where it will be at the end. Throws if it is
    /// pinned, or if something written later takes it elsewhere before the camera is there.
    /// </summary>
    public Animation ZoomTo(Drawable drawable, double margin = 0.5)
    {
        ArgumentNullException.ThrowIfNull(drawable);
        ValueChecks.CheckNotNegative(margin, nameof(margin));
        drawable.Followers.CheckCanHave(_stage);

        return _stage.Animator.Make("Camera.ZoomTo", timing => _stage.Animator.AfterPlay(() =>
        {
            CheckIsNotPinned(drawable);
            Drawable[] labels = [.. drawable.Contents.Labels];
            var box = _stage.Clock.At(timing.End, () => FindBox(drawable, labels));
            var (width, height) = (box.Width + 2 * margin, box.Height + 2 * margin);
            GoTo(box.Center, Math.Max(width, height / _heightPerWidth), timing);
            KeepInPlace(drawable, labels, timing.End);
        }));
    }

    /// <summary>Back to the whole scene.</summary>
    public Animation Reset() =>
        _stage.Animator.Make("Camera.Reset", timing => GoTo((0, 0), _fullWidth, timing));

    /// <summary>
    /// Lets a function say where it is, from now on and until Unbind: <c>camera.Bind(c => c.Center = (x, 0))</c>. It
    /// is asked again for each picture, by the same rules as for a drawable. What it does not set stays free.
    /// </summary>
    public Camera Bind(Action<Camera> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        _stage.Clock.RefuseWhileDrawing(nameof(Bind));

        _ = new BoundFunction(_stage, _properties, nameof(Camera), isSeenAt: _ => true, () => set(this));

        return this;
    }

    /// <summary>Ends all that Bind has begun, and leaves the camera where it is. Throws if nothing is bound.</summary>
    public void Unbind()
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Unbind));

        _properties.Unbind();
    }

    private void GoTo(Point center, double width, Timing timing)
    {
        _center.ChangeTo(center, timing);
        _width.ChangeTo(width, timing);
    }

    /// <summary>
    /// Throws, once the script is there, if a thing or its labels are not where the camera goes any more. A label that
    /// it gets after the zoom does not count.
    /// </summary>
    private void KeepInPlace(Drawable drawable, Drawable[] labels, Moment time) => _stage.Expectations.Expect(
        time,
        _stage.Clock.At(time, () => FindBox(drawable, labels)),
        () => FindBox(drawable, labels),
        (before, after) => before.IsNear(after),
        () => new InvalidOperationException(
            $"The {drawable.Description}{(labels.Length > 0 ? ", with its labels," : "")} is not where the camera "
            + $"goes, which was worked out for {time} when the zoom was played. Write what moves it in the same Play "
            + "or before"));

    private static void CheckIsNotPinned(Drawable drawable)
    {
        if (drawable.Contents.Shapes.FirstOrDefault(it => it.Placement.IsPinned) is not { } pinned) return;

        throw new InvalidOperationException(
            $"The {pinned.Description} is pinned to the picture, so the camera cannot get any closer to it");
    }

    /// <summary>Around a thing and those of its labels that are still there.</summary>
    private static Box FindBox(Drawable drawable, Drawable[] labels) => Box.Around(
    [
        .. labels.Where(label => !label.Presence.HasGoneBy(label.Stage.Clock.Now))
            .Prepend(drawable)
            .SelectMany(it => it.Bounds.Corners),
    ]);
}

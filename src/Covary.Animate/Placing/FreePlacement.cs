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
    // about a pixel, in units of the scene
    private const double LargestJump = 0.01;

    private readonly Track<Point> _center =
        properties.Add(nameof(Center), center, Point.Lerp, Point.CheckFinite);

    private readonly Track<double> _angle =
        properties.Add(nameof(Angle), 0.0, double.Lerp, ValueChecks.CheckFinite);

    private readonly Track<double> _scale =
        properties.Add(nameof(Scale), 1.0, double.Lerp, ValueChecks.CheckPositive);

    private readonly Track<bool> _isPinned = properties.AddSwitch(nameof(Pinned), false);

    // null for anything but a Live, and words that are held at a side
    private Anchor? _anchor;

    /// <summary>The group that it is in, or what it is kept beside.</summary>
    public Attachment Attachment { get; } = new(properties, canvas.Stage.Clock);

    // each of the three is worked out without the other two, so that a change that goes by one leaves those free. Only
    // the middle of words that are held at a side goes by all
    public override Point Center => ToScene is { } toScene
        ? canvas.FromScene(toScene.Map(ArmBefore))
        : Attachment.ToCanvas.Map(MiddleFromOrigin + _center.Now);

    public override Point CenterOnScene => OnScene.Map(Similarity.Identity).Map(ArmBefore);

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
    /// OnCanvas as a map that can be undone. For a thing that is kept beside another, only the angle and the scale
    /// count.
    /// </summary>
    public Similarity ToCanvas => Attachment.ToCanvas.After(Own);

    /// <summary>
    /// OnScene as a map that can be undone, if the thing goes straight to the scene, and otherwise null. See
    /// <see cref="Attachment.ToScene"/>.
    /// </summary>
    public Similarity? ToScene => Attachment.ToScene?.After(Own);

    /// <summary>Whether its canvas has only been moved, turned and grown, so that shapes on it keep theirs.</summary>
    public bool IsOnSimilarCanvas => canvas.OnScene.IsSimilarity;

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

    // the place comes last, as nobody can tell that of something that is kept beside another on a bent plane. For words
    // that are held at a side it is that of the side, as it was written
    public override string Description => Attachment.Description
        ?? string.Create(CultureInfo.InvariantCulture, $"at ({ToCanvas.Center.X:0.##}, {ToCanvas.Center.Y:0.##})");

    public override FreePlacement Free => this;

    /// <summary>Its center, angle and scale without those of its group.</summary>
    public Similarity Own => new(Origin + _center.Now, _angle.Now, _scale.Now);

    /// <summary>
    /// The arrow from the point that it is held at to its middle, as it has turned and grown. It is (0, 0) for most.
    /// </summary>
    public Point Arm => ArmBefore is var arm && arm == (0, 0)
        ? arm
        : new Similarity((0, 0), _angle.Now, _scale.Now).Map(arm);

    /// <summary>Whether it has been moved, turned, grown, pinned or put beside something since it was made.</summary>
    public bool HasChanged
    {
        get
        {
            // At is not noted as a read. No place is worked out from this, and it can change at the same moment. A
            // function that is bound may need what a Live gives, which is what wants to know this
            var now = canvas.Stage.Clock.Now;

            return _center.IsBoundAt(now) || _angle.IsBoundAt(now) || _scale.IsBoundAt(now)
                || (_center.At(now), _angle.At(now), _scale.At(now)) != ((0, 0), 0, 1)
                || Pinned || Attachment.Beside is not null;
        }
    }

    /// <summary>Where it has to be on the canvas to look the same without its group.</summary>
    public Similarity Alone =>
        Attachment.Beside is null ? new Similarity(OnCanvas.Map((0, 0)), Angle, Scale) : Own;

    // where its center is counted from. What is beside something stands there, wherever it is held
    private Point Origin => Attachment.Beside is null && _anchor is { } anchor ? anchor.Now : (0, 0);

    // the arrow before it has turned or grown
    private Point ArmBefore => _anchor?.Arm ?? (0, 0);

    // where its middle is on its canvas or in its group, but for its center
    private Point MiddleFromOrigin => _anchor?.Read(() => Origin + ArmsToCanvas().Map(Arm)) ?? (0, 0);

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
        Put();

        // a function can still set the size of words that are held at a side, which moves their middle
        if (properties.Draft is not { } draft || _anchor is not { } anchor) return;
        draft.OnceSet(() =>
        {
            Put();
            if (draft.Change is { } timing) anchor.KeepStill(timing, () => MiddleFromOrigin - MapBack(center));
        });

        void Put() => Set(_center, MapBack(center) - properties.BeforeBinding(() => MiddleFromOrigin));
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

    /// <summary>
    /// Takes its middle to a point of the canvas in a straight line, also if the words of a text get longer, larger or
    /// turned about their side meanwhile.
    /// </summary>
    public void MoveTo(Point center, Timing timing)
    {
        if (_anchor is not { IsOfWords: true })
        {
            properties.Change(() => SetCenter(center), timing);
            return;
        }

        Attachment.KeepStillForFixedPlace(timing);
        var from = HoldCenter(timing);
        Follow(fraction => Point.Lerp(from, center, fraction), timing);
    }

    /// <summary>
    /// Takes its middle along a path, which gives a point of the canvas for each fraction. Throws if it is not at the
    /// beginning of that.
    /// </summary>
    public void MoveAlong(Func<double, Point> path, Timing timing)
    {
        Attachment.KeepStillForFixedPlace(timing);
        var from = HoldCenter(timing);
        var start = canvas.Stage.Clock.At(timing.Start, () => path(0));
        if ((start - from).Length * canvas.Unit > LargestJump)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The path starts at ({start.X:0.##}, {start.Y:0.##}), but at {timing.Start} the thing that goes along "
                + $"it is at ({from.X:0.##}, {from.Y:0.##}), so it would jump. Put it there first"));
        }

        Follow(path, timing);
    }

    public void MoveBy(Point offset, Timing timing)
    {
        if (canvas.Stage.Clock.At(timing.Start, () => Attachment is { IsKept: false, ToScene: not null }))
        {
            throw new InvalidOperationException(
                "These are words of a text on a plane that has been stretched. They stay in line with that, so nobody "
                + "knows how far this offset is for them. MoveTo takes them to a point");
        }

        var own = Attachment.MapBackArrow(offset, timing);
        _center.Change((from, fraction) => from + fraction * own, timing);
    }

    /// <summary>
    /// Rotates about a point of the canvas. Without one it is about the point that it is held at, which is the middle
    /// for most, and stays free to move.
    /// </summary>
    public void Rotate(double angle, Point? about, Timing timing)
    {
        if (about is { } point) GoAbout(point, fraction => new Similarity((0, 0), fraction * angle, 1), timing);
        _angle.Change((from, fraction) => from + fraction * angle, timing);
    }

    /// <summary>Scales about a point of the canvas, or about the one that it is held at.</summary>
    public void ScaleBy(double factor, Point? about, Timing timing)
    {
        if (about is { } point)
            GoAbout(point, fraction => new Similarity((0, 0), 0, double.Lerp(1, factor, fraction)), timing);
        _scale.Change((from, fraction) => from * double.Lerp(1, factor, fraction), timing);
    }

    /// <summary>
    /// For words that are held at a side or are part of a text, and for a Live, which is where its function puts it
    /// until something moves it. The center then says how far it is from there.
    /// </summary>
    /// <param name="find">Where the function puts it now.</param>
    /// <param name="findArm">The arrow from there to its middle, before it was turned or grown.</param>
    /// <param name="name">Of the thing, for messages.</param>
    /// <param name="mover">What moves its middle, for messages.</param>
    /// <param name="isOfWords">Whether it is for words, and not for what a function gives.</param>
    public void HoldAt(
        Func<Point> find, Func<Point> findArm, Func<string> name, string mover, bool isOfWords = false) =>
        _anchor = new Anchor(canvas.Stage, find, findArm, name, mover) { IsOfWords = isOfWords };

    /// <summary>Puts it beside something from now on. It can move away from there, and keeps that distance.</summary>
    public void KeepBeside(Beside place)
    {
        if (Pinned) throw CannotBePinned(place);
        Attachment.CheckIsFree(place);

        _center.Now = (0, 0);
        Attachment.KeepBeside(place);
    }

    /// <summary>
    /// Ends that. It stays where one sees it, as large and as far turned as it is, and also on the picture if what it
    /// was beside is pinned.
    /// </summary>
    public void LetGo()
    {
        var (seen, wasPinned) = (OnScene.Map(Similarity.Identity), IsPinned);
        Attachment.LetGo();
        if (wasPinned && !IsPinned) _isPinned.Now = true;

        // the canvas and the group may have turned it, and until now they had no say
        if (Attachment.ToScene is { } group)
        {
            Start(group, seen);
            return;
        }

        if (IsPinned && !canvas.IsPinned) seen = canvas.Stage.Camera.ToPicture.After(seen);
        var onScene = canvas.OnScene;
        Start(
            Attachment.ToCanvas,
            new Similarity(canvas.FromScene(seen.Center), seen.Angle - onScene.Angle, seen.Scale / onScene.Scale));

        void Start(Similarity from, Similarity place)
        {
            _center.Now = from.MapBack(place.Center) - Origin;
            _angle.Now = place.Angle - from.Angle;
            _scale.Now = place.Scale / from.Scale;
        }
    }

    /// <summary>Lets something that has just been made be beside another from the start.</summary>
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

    /// <summary>Throws if it grows in that time, or if it is told to later on.</summary>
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

    /// <summary>
    /// The point of its group, or whatever else it goes along with, that is at a point of the canvas now.
    /// </summary>
    private Point MapBack(Point onCanvas) => Attachment.ToScene is { } toScene
        ? toScene.MapBack(canvas.OnScene.Map(onCanvas))
        : Attachment.ToCanvas.MapBack(onCanvas);

    /// <summary>
    /// Takes an arrow in the thing to the one between the same two places of its canvas, or of its group. Words keep
    /// their shape on a plane that is stretched, so there it is another one.
    /// </summary>
    private LinearMap ArmsToCanvas()
    {
        // on a plane that has been pressed flat there is none, and only words with an arm need it
        if (ArmBefore == (0, 0)) return LinearMap.Identity;
        var carried = new Similarity((0, 0), Attachment.Angle, Attachment.Scale);

        return new LinearMap(Map((1, 0)), Map((0, 1)));

        Point Map(Point arrow) => carried.MapBackArrow(canvas.MapBackArrow(carried.Map(arrow)));
    }

    private void Set<T>(Track<T> track, T value)
    {
        if (properties.Draft?.Change is { } timing) Attachment.KeepStillForFixedPlace(timing);
        track.Now = value;
    }

    /// <summary>Where its middle is on the canvas when a change to a fixed place starts.</summary>
    private Point HoldCenter(Timing timing) => canvas.Stage.Clock.Hold(timing, () =>
    {
        Attachment.CheckIsNotKept();

        return Center;
    });

    /// <summary>Keeps its middle on a path over the canvas, whatever else moves that in the thing itself.</summary>
    private void Follow(Func<double, Point> path, Timing timing)
    {
        _center.Change(
            (_, fraction, time) => canvas.Stage.Clock.At(time, () => MapBack(path(fraction)) - MiddleFromOrigin),
            timing);

        // that and the path can go by things that are still told to change before the end
        canvas.Stage.Expectations.CheckWhenReached(timing.End, _center.Refresh);
    }

    /// <summary>
    /// Takes the middle around a point of the canvas, or closer to it or further off, while the thing itself is turned
    /// or scaled by the same part.
    /// </summary>
    private void GoAbout(Point point, Func<double, Similarity> partOf, Timing timing)
    {
        Attachment.KeepStillForFixedPlace(timing);
        var (pivot, arm, arms) = canvas.Stage.Clock.Hold(timing, () =>
        {
            Attachment.CheckIsNotKept();
            var (arm, arms) = (Arm, ArmsToCanvas());
            _anchor?.KeepStill(timing, () => Origin + ArmsToCanvas().Map(arm) - MapBack(point));

            return (MapBack(point) - Origin, arm, arms);
        });

        // the center says where the anchor is, and that is one arm from the middle, which has turned as well
        _center.Change((from, fraction) =>
        {
            var part = partOf(fraction);

            return pivot + part.Map(from + arms.Map(arm) - pivot) - arms.Map(part.Map(arm));
        }, timing);
    }

    private static InvalidOperationException CannotBePinned(Beside place) =>
        new($"What is kept {place.Description} goes with that, so it cannot be pinned. Pin what it is beside");
}

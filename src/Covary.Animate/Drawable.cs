using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Functions;
using Covary.Animate.Geometry;
using Covary.Animate.Placing;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// Something that can be on a scene. Setting a property changes it now. A method that gives an <see cref="Animation"/>
/// changes it over time.
/// </summary>
public abstract class Drawable
{
    private const double PulseSize = 0.2;

    private readonly Track<double> _opacity;
    private readonly Track<int> _layer;
    private readonly Track<double> _swelling;

    // null if the script itself made it
    private readonly Run? _madeIn;

    /// <summary>With its middle at a point of a canvas or, if it follows something, wherever that is.</summary>
    private protected Drawable(ICanvas canvas, Point center, IFollowedPlace? follows = null)
    {
        center.CheckIsOn(canvas, nameof(center));

        Surroundings = new Surroundings(this, canvas);
        Contents = new Contents(this);
        Followers = new Followers(this);
        Properties = new Properties(Name, Stage.Clock, Stage.Memory, name => Stage.Cast.NoteSet(this, name));
        Placement = follows is null
            ? new FreePlacement(canvas, Properties, center)
            : new FollowingPlacement(canvas, follows);
        Presence = new Presence(this, Properties);
        _madeIn = Stage.Clock.Run;
        _opacity = Properties.Add(nameof(Opacity), 1.0, MixOpacities, ValueChecks.CheckFromZeroToOne);
        _swelling = Properties.Add("Pulse", 1.0, double.Lerp, ValueChecks.CheckNotNegative);
        _layer = Properties.AddSwitch(nameof(Layer), 0);
    }

    /// <summary>
    /// Where its middle is now, in the coordinates of its canvas and after everything it and its groups have been
    /// through. Setting it puts the middle there. For a dot or a circle it is the point it was made at, and otherwise
    /// the middle of the box around the shape as it was made.
    /// </summary>
    /// <remarks>
    /// A shape that follows others cannot be moved, and throws. So does one that is to go to a point while its group
    /// moves, turns or grows, as it would end somewhere else. With a Number x, <c>dot.Center = (x, 0)</c> reads x once,
    /// and <see cref="DrawableExtensions.Bind"/> goes on reading it.
    /// </remarks>
    public Point Center
    {
        get => PlaceToGoBy.Center.ReadOn(Canvas);
        set
        {
            value.CheckIsOn(Canvas, nameof(Center));
            Placement.Free.SetCenter(value);
        }
    }

    /// <summary>How far it has been turned, with its groups, in radians and anticlockwise.</summary>
    public double Angle { get => Placement.Angle; set => Placement.Free.SetAngle(value); }

    /// <summary>
    /// How many times larger it has become, with its groups. Words and dots grow too, and lines keep their width.
    /// Throws unless it is above 0.
    /// </summary>
    public double Scale { get => Placement.Scale; set => Placement.Free.SetScale(value); }

    /// <summary>
    /// From 0, which cannot be seen, to 1. It holds for everything in it or on it as well. Throws if it is outside of
    /// that.
    /// </summary>
    public double Opacity { get => _opacity.Now; set => _opacity.Now = Easing.WithoutRounding(value); }

    /// <summary>
    /// Higher ones are drawn on top. Within a layer, whatever came last is on top. That of a group or a plane is added
    /// to those of everything in it or on it.
    /// </summary>
    public int Layer { get => _layer.Now; set => _layer.Now = value; }

    /// <summary>
    /// True keeps it in its place on the picture when the camera moves: where one sees it with the whole scene in view.
    /// It holds for everything in it or on it as well. A shape that follows others goes with them, and throws.
    /// </summary>
    public bool Pinned
    {
        get => Placement is FreePlacement { Pinned: true };
        set => Placement.Free.Pinned = value;
    }

    /// <summary>
    /// The smallest box around it now, in units of the scene. The width of lines is left out, and so is how much of it
    /// is there while it comes or goes. Throws for a plane without limits.
    /// </summary>
    public Box Bounds => Stage.Expectations.Read(
        () =>
        {
            _ = PlaceToGoBy; // throws if it has turned into something else
            CheckLimits();

            return Stage.Memory.Answer(() =>
            {
                Point[] all = [.. PiecesOnScene().SelectMany(piece => piece.Extent)];
                if (all.Length > 0) return Box.Around(all);

                throw new InvalidOperationException(
                    $"There is nothing to see of the {Description} at {Stage.Clock.Now}, so there is no box around it");
            });
        },
        (before, after) => before.IsNear(after),
        () => $"the box around the {Description}");

    internal ICanvas Canvas => Surroundings.Canvas;

    internal Stage Stage => Canvas.Stage;

    /// <summary>The colour of a label if nobody says.</summary>
    internal virtual SceneColor ColorOfLabel => SceneColor.Ink;

    /// <summary>Whether there is a box around it.</summary>
    internal virtual bool HasLimits => true;

    /// <summary>Whether it was made in a function that draws, and is gone after that picture.</summary>
    internal bool IsForOnePicture => _madeIn is not null;

    /// <summary>
    /// Whether it was made in the function that is running, or in the script if none is. Only then can it be put in a
    /// group, or beside something.
    /// </summary>
    internal bool IsFromHere => _madeIn == Stage.Clock.Run;

    internal Placement Placement { get; }

    /// <summary>
    /// Where it is, for a script that reads that. Throws in a function that is asked again for each picture if the
    /// thing has turned into another one, as whatever goes by its place would stay behind.
    /// </summary>
    internal Placement PlaceToGoBy
    {
        get
        {
            // at the last moment it is still right, and Unbind reads everything once more then
            var now = Stage.Clock.Now;
            if (Stage.Clock.Run?.Asking is { } function
                && Stage.Cast.DescribeSuccessor(this, now) is { } successor
                && Stage.Cast.DescribeSuccessor(this, now.JustBefore) is not null)
            {
                throw new InvalidOperationException(
                    $"The {function.Description} goes by the place of the {Description} at {now}, but that "
                    + $"{successor}. What is bound goes by its function until Unbind");
            }

            return Placement;
        }
    }

    internal Presence Presence { get; }

    /// <summary>What it is in and on.</summary>
    internal Surroundings Surroundings { get; }

    /// <summary>What is in it.</summary>
    internal Contents Contents { get; }

    internal Followers Followers { get; }

    /// <summary>How many times larger a Pulse makes it now. Everybody else sees the same Scale all the time.</summary>
    internal double Swelling => _swelling.Now;

    /// <summary>For messages. There may be thirty dots, so it says where this one is: Dot at (1, 2).</summary>
    internal virtual string Description => $"{Kind} {Placement.Description}";

    /// <summary>The same without the place, such as Dot.</summary>
    internal virtual string Kind => Name;

    /// <summary>The point of the scene that stays where it is while this comes in with Grow.</summary>
    internal virtual Point GrowsFrom => Placement.CenterOnScene;

    private protected Properties Properties { get; }

    // without the `1 of a type with a parameter
    private string Name => GetType().Name.Split('`')[0];

    /// <summary>Brings it in as a pen would: lines from their start, and a fill last. Throws if it is there.</summary>
    public Animation Draw() => Enter(nameof(Draw), Appearance.DrawPart);

    /// <summary>Brings it in by letting it slowly appear. Throws if it is there already.</summary>
    public Animation FadeIn() => Enter(nameof(FadeIn), Appearance.FadePart);

    /// <summary>
    /// Brings it in from a single point: its middle, or the tail of an arrow. Throws if it is there already.
    /// </summary>
    public Animation Grow() => Enter(nameof(Grow), (full, fraction) => Appearance.GrowPart(full, fraction, this));

    /// <summary>
    /// Lets it slowly disappear, and takes it off the scene with everything in it or on it. What has been told to go
    /// already, or is in the same Play, does so in its own way. Throws if this is not there.
    /// </summary>
    /// <remarks>
    /// Whatever goes in its own way has to be gone by then, or it throws. Only a member of a group can take longer, if
    /// both go in one Play and start together.
    /// </remarks>
    public Animation FadeOut() => Leave(nameof(FadeOut), Appearance.FadePart);

    /// <summary>Draw backwards. After that it is off the scene, as with FadeOut. Throws if it is not there.</summary>
    public Animation Erase() => Leave(nameof(Erase), Appearance.DrawPart);

    /// <summary>Changes the opacity, from 0 to 1. Unlike with FadeOut, it stays on the scene at 0.</summary>
    public Animation FadeTo(double opacity)
    {
        opacity = Easing.WithoutRounding(opacity);
        ValueChecks.CheckFromZeroToOne(opacity, nameof(opacity));

        return MakeChange(nameof(FadeTo), timing => _opacity.ChangeTo(opacity, timing));
    }

    /// <summary>
    /// Takes its middle to a point in a straight line. Throws if its group changes at the same time, as it would end
    /// somewhere else.
    /// </summary>
    public Animation MoveTo(Point center)
    {
        Point.CheckFlat(center, nameof(center));
        center.CheckIsOn(Canvas, nameof(center));
        var placement = Placement.Free;

        return MakeChange(nameof(MoveTo), timing => placement.MoveTo(center, timing));
    }

    /// <summary>
    /// Moves it to the right by the X of the offset, and up by its Y. If its group changes at the same time, it goes
    /// along with that as well, like somebody who walks through a moving train.
    /// </summary>
    public Animation MoveBy(Point offset)
    {
        Point.CheckFlat(offset, nameof(offset));
        var placement = Placement.Free;

        return MakeChange(nameof(MoveBy), timing => placement.MoveBy(offset, timing));
    }

    /// <summary>
    /// Turns it anticlockwise by an angle in radians. Without a point it is about its middle or, for words with an
    /// anchor, about that side, and only then can it move at the same time.
    /// </summary>
    public Animation Rotate(double angle, Point? about = null)
    {
        ValueChecks.CheckFinite(angle, nameof(angle));
        if (about is { } pivot) Point.CheckFlat(pivot, nameof(about));
        var placement = Placement.Free;

        return MakeChange(nameof(Rotate), timing => placement.Rotate(angle, about, timing));
    }

    /// <summary>
    /// Makes it larger by a factor above 0, or smaller if that is below 1. The point stays where it is, or else its
    /// middle or its anchor does.
    /// </summary>
    public Animation ScaleBy(double factor, Point? about = null)
    {
        ValueChecks.CheckPositive(factor, nameof(factor));
        if (about is { } pivot) Point.CheckFlat(pivot, nameof(about));
        var placement = Placement.Free;

        return MakeChange(nameof(ScaleBy), timing => placement.ScaleBy(factor, about, timing));
    }

    /// <summary>Swells by a fifth and goes back, to draw the eye.</summary>
    public Animation Pulse()
    {
        // 4t(1 - t) is 1 in the middle and 0 at both ends, so it is back at the end with any easing
        return MakeChange(nameof(Pulse), timing => _swelling.Change(
            (from, fraction) => from + PulseSize * 4 * fraction * (1 - fraction), timing));
    }

    /// <summary>
    /// Turns it into something that is not on the scene yet. Afterwards that is there and this is not. Shapes bend into
    /// each other, groups go member by member, and letters that two texts share go to their new places.
    /// </summary>
    /// <remarks>
    /// Both can move and change meanwhile. What comes takes the place of this from the back to the front, on its own
    /// layer. To keep this one, turn a copy: <c>a.Copy().TurnInto(b)</c>. Throws if either is in or on the other, or if
    /// something that stays follows this, such as an arrow to it. That can turn into another arrow in the same Play. Of
    /// a network, turn the nodes, and let the edges fade out and in.
    /// </remarks>
    public Animation TurnInto(Drawable other) => Transformation.Make($"{Name}.{nameof(TurnInto)}", this, other);

    /// <summary>
    /// Ends all that Bind has begun on it. Whatever was bound stays as it is now, and can be set and changed again.
    /// Throws if nothing is bound.
    /// </summary>
    public void Unbind()
    {
        Stage.Clock.RefuseWhileDrawing(nameof(Unbind));

        Properties.Unbind();
    }

    /// <summary>
    /// Writes something beside it, in the colour it has now, or inside it, in Ink. That comes, goes, moves and grows
    /// with it, and always reads from left to right. Without a side it is beyond the tip of an arrow, at the right end
    /// of a curve, and above anything else.
    /// </summary>
    /// <remarks>If the thing is on the scene already, the label shows at once.</remarks>
    public Text Label(string text, Side? side = null, SceneColor? color = null, double? size = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Labels.Add(this, side, new Text(Canvas, (0, 0), text, color ?? Labels.ColorOn(this, side), size));
    }

    /// <summary>
    /// Writes words from a function beside it or inside it, which are worked out again for each picture, such as a
    /// number that counts. The rules of <see cref="Scene.Live"/> hold for the function, and the side is as for a text.
    /// </summary>
    public Live Label(Func<string> text, Side? side = null, SceneColor? color = null, double? size = null) =>
        Labels.Add(this, side, Live.Write(Canvas, (0, 0), text, color ?? Labels.ColorOn(this, side), size));

    /// <summary>What it looks like now, in its own coordinates, where its middle is (0, 0).</summary>
    internal abstract IReadOnlyList<Piece> OwnPieces();

    /// <summary>
    /// The same for a picture in which things are that many times larger, if it can be drawn more finely. Only a
    /// picture asks for this, so that where things are never goes by the camera.
    /// </summary>
    internal virtual IReadOnlyList<Piece> PiecesUpClose(double zoom) => OwnPieces();

    /// <summary>What it looks like when it has fully come in, in units of the scene.</summary>
    internal IEnumerable<Piece> PiecesOnScene() => FindPieces(it => it.OwnPieces());

    /// <summary>What it looks like when it has fully come in, as finely as a picture needs it.</summary>
    internal IEnumerable<Piece> PiecesOnPicture(double zoom) =>
        FindPieces(it => it.PiecesUpClose(zoom));

    /// <summary>
    /// The same when only a part of it has been drawn, from 0 to 1. A pen draws lines from their start, and then the
    /// fill.
    /// </summary>
    internal virtual IEnumerable<Piece> PiecesDrawn(double zoom, double fraction) =>
        PiecesOnPicture(zoom).SelectMany(piece => Pen.FirstPart(piece, fraction));

    /// <summary>What it looks like in the coordinates of its canvas.</summary>
    internal IEnumerable<Piece> PiecesOnCanvas() => Canvas.Edges is null
        ? Contents.Shapes.SelectMany(it => it.OwnPieces().Select(piece => piece.Map(it.Placement.OnCanvas)))
        : PiecesOnScene().Select(piece => piece.Map(new Mapping(Canvas.FromScene, 1 / Canvas.OnScene.Scale)));

    /// <summary>Changes over time whatever a function sets on it.</summary>
    internal Animation Change(Action set) => MakeChange(nameof(Change), timing => Properties.Change(set, timing));

    /// <summary>Lets a function set some of its properties again for each picture.</summary>
    internal void Bind(Action set)
    {
        Stage.Clock.RefuseWhileDrawing(nameof(Bind));

        _ = new BoundFunction(
            Stage, Properties, Description, time => Followers.Any || Stage.Cast.IsAnythingThere(this, time), set);
    }

    /// <summary>Throws if there is no box around it.</summary>
    internal void CheckLimits()
    {
        if (!HasLimits)
        {
            throw new InvalidOperationException(
                $"The {Description} has no limits, so there is no box around it. Give it some, such as x: (-5, 5)");
        }

        if (!Contents.Shapes.Any())
        {
            throw new InvalidOperationException(
                $"The {Description} is empty at {Stage.Clock.Now}, so there is no box around it and nothing can go by "
                + "where it is");
        }
    }

    /// <summary>For a copy that has just been made.</summary>
    internal void StartAt(double opacity, int layer)
    {
        _opacity.StartAt(opacity);
        _layer.StartAt(layer);
    }

    /// <summary>Another of the same kind that looks the same. The copier puts it in its place.</summary>
    internal abstract Drawable CopyShape(Copier copier);

    /// <summary>An animation that needs it to be on the scene when it starts.</summary>
    private protected Animation MakeChange(string name, Action<Timing> change) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            change(timing);

            // it can still be taken away before that, and would come back without having changed
            Stage.Animator.AfterPlay(CheckIsThere);
            Stage.Expectations.CheckWhenReached(timing.Start, CheckIsThere);

            void CheckIsThere() => Stage.Cast.CheckThere(this, timing.Start, "change");
        });

    private Animation Enter(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            Stage.Cast.Enter(Contents.WithLabels, partly, timing);
            Stage.Animator.AfterPlay(() => Stage.Cast.CheckCarriersStay(Contents.WithLabels, timing.Start));
        });

    private Animation Leave(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing => Stage.Cast.Leave(this, partly, timing), leaving: this);

    // an easing can also be off by rounding
    private static double MixOpacities(double from, double to, double t) =>
        Easing.WithoutRounding(double.Lerp(from, to, t));

    /// <summary>What it looks like on the scene, cut off where its canvas ends.</summary>
    private protected IEnumerable<Piece> FindPieces(Func<Drawable, IReadOnlyList<Piece>> own) =>
        Contents.Shapes.SelectMany(it =>
        {
            var onScene = own(it).Select(piece => piece.Map(it.Placement.OnScene));

            // what is pinned keeps its place on the picture, and is not where the axes are any more
            if (it.Canvas.Edges is not { } edges || (it.Placement.IsPinned && !it.Canvas.IsPinned)) return onScene;
            var part = it.PartWithOwner;

            return onScene.SelectMany(edges.Cut).Select(piece => part < 1 ? piece.Faded(part) : piece);
        });

    /// <summary>
    /// How much one sees of it as a label, when what it belongs to leaves the edges of its axes. Words are never cut.
    /// </summary>
    private double PartWithOwner => Surroundings.Owner is { } owner
        ? owner.PiecesOnScene().Select(piece => piece.Opacity).DefaultIfEmpty(0).Max()
        : 1;
}

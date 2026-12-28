using Covary.Animate.Drawing;
using Covary.Animate.Following;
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
        Surroundings = new Surroundings(this, canvas);
        Properties = new Properties(Name, Stage.Clock);
        Placement = follows is null
            ? new FreePlacement(canvas, Properties, center)
            : new FollowingPlacement(canvas, follows);
        Presence = new Presence(this, Properties);
        _madeIn = Stage.Clock.Run;
        _opacity = Properties.Add(nameof(Opacity), 1.0, double.Lerp, ValueChecks.CheckFromZeroToOne);
        _swelling = Properties.Add("Pulse", 1.0, double.Lerp, ValueChecks.CheckNotNegative);

        // there is nothing between two layers, so it changes at once
        _layer = Properties.Add(nameof(Layer), 0, (from, to, t) => t > 0 ? to : from);
    }

    /// <summary>
    /// Where its middle is now, in the coordinates of its canvas and after everything it and its groups have been
    /// through. Setting it puts the middle there. For a dot, a circle or a text it is the point it was made at, and
    /// otherwise the middle of the box around the shape as it was made.
    /// </summary>
    /// <remarks>
    /// A shape that follows others cannot be moved, and throws. So does one that is to go to a point while its group
    /// moves, turns or grows, as it would end somewhere else.
    /// </remarks>
    public Point Center { get => Placement.Center; set => Placement.Free.SetCenter(value); }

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
    public double Opacity { get => _opacity.Now; set => _opacity.Now = value; }

    /// <summary>
    /// Higher ones are drawn on top. Within a layer, whatever came last is on top. That of a group is added to those of
    /// its members.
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
    public Box Bounds
    {
        get
        {
            CheckLimits();

            return Stage.Memory.Answer(() => Box.Around([.. PiecesOnScene().SelectMany(piece => piece.Extent)]));
        }
    }

    internal ICanvas Canvas => Surroundings.Canvas;

    internal Stage Stage => Canvas.Stage;

    /// <summary>What comes and goes by itself in it: the thing, or the members of a group.</summary>
    internal virtual IEnumerable<Drawable> Leaves => [this];

    /// <summary>What has a shape in it: the thing, the members of a group, or what a Live shows now.</summary>
    internal virtual IEnumerable<Drawable> Shapes => [this];

    /// <summary>
    /// What to draw for it now, from the back to the front, if it is no group. Only a Live has more than itself, as the
    /// labels of what it shows are not on the scene.
    /// </summary>
    internal virtual IEnumerable<Drawable> Parts => [this];

    /// <summary>The thing that one sees, which is another one for a Live.</summary>
    internal virtual Drawable Seen => this;

    /// <summary>Its labels, those of its members, and the labels of labels.</summary>
    internal virtual IEnumerable<Drawable> AllLabels => Surroundings.Labels.SelectMany(label => label.WithLabels);

    /// <summary>All that comes in with it. Labels are last, so that they are on top.</summary>
    internal IEnumerable<Drawable> WithLabels => Leaves.Concat(AllLabels);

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

    /// <summary>
    /// Whether a shape goes by where this is, or something in it or on it. That can be seen even if this cannot.
    /// </summary>
    internal bool IsFollowed { get; private set; }

    internal Placement Placement { get; }

    internal Presence Presence { get; }

    internal Surroundings Surroundings { get; }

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
    public Animation Draw() => Enter(nameof(Draw), DrawPart);

    /// <summary>Brings it in by letting it slowly appear. Throws if it is there already.</summary>
    public Animation FadeIn() => Enter(nameof(FadeIn), FadePart);

    /// <summary>
    /// Brings it in from a single point: its middle, or the tail of an arrow. Throws if it is there already.
    /// </summary>
    public Animation Grow() =>
        Enter(nameof(Grow), (full, fraction) => full with { Grown = fraction, GrowsWith = this });

    /// <summary>
    /// Lets it slowly disappear, and takes it off the scene with everything in it or on it. Throws if it is not there.
    /// </summary>
    public Animation FadeOut() => Leave(nameof(FadeOut), FadePart);

    /// <summary>Draw backwards. After that it is off the scene, as with FadeOut. Throws if it is not there.</summary>
    public Animation Erase() => Leave(nameof(Erase), DrawPart);

    /// <summary>Changes the opacity, from 0 to 1. Unlike with FadeOut, it stays on the scene at 0.</summary>
    public Animation FadeTo(double opacity)
    {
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
    /// Turns it anticlockwise by an angle in radians, about a point or about its middle. Only about its middle can it
    /// move at the same time.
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
    /// middle does.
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
    /// The same with words that are worked out again for each picture, such as a number that counts. The rules of
    /// <see cref="Scene.Live"/> hold for the function.
    /// </summary>
    public Live Label(Func<string> text, Side? side = null, SceneColor? color = null, double? size = null) =>
        Labels.Add(this, side, Live.Write(Canvas, (0, 0), text, color ?? Labels.ColorOn(this, side), size));

    /// <summary>What it looks like now, in its own coordinates, where its middle is (0, 0).</summary>
    internal abstract IReadOnlyList<Piece> OwnPieces();

    /// <summary>What it looks like when it has fully come in, in units of the scene.</summary>
    internal IEnumerable<Piece> PiecesOnScene() => Shapes.SelectMany(it => it.OwnPieces(it.Placement.OnScene));

    /// <summary>The same in the coordinates of its canvas.</summary>
    internal IEnumerable<Piece> PiecesOnCanvas() => Shapes.SelectMany(it => it.OwnPieces(it.Placement.OnCanvas));

    /// <summary>Changes over time whatever a function sets on it.</summary>
    internal Animation Change(Action set) => MakeChange(nameof(Change), timing => Properties.Change(set, timing));

    /// <summary>Throws unless a shape or the camera of this scene can go by where it is.</summary>
    internal void CheckCanBeFollowed(Stage stage)
    {
        if (Stage != stage) throw new ArgumentException($"The {Description} belongs to another scene");
        CheckLimits();
    }

    /// <summary>Notes that a shape goes by where it is from now on. Throws if that cannot be.</summary>
    internal void StartToBeFollowed(Stage stage)
    {
        CheckCanBeFollowed(stage);

        // one that a function makes is gone after the picture
        if (Stage.Clock.IsDrawing) return;
        foreach (var it in Leaves.SelectMany(leaf => leaf.Surroundings.Carriers)) it.IsFollowed = true;
    }

    /// <summary>
    /// Gives a copy the place, the opacity and the layer of the original. If it has no copy of its group, it also gets
    /// what the original has from that.
    /// </summary>
    internal void StartLike(Drawable original, bool withGroup)
    {
        var from = original.Surroundings;
        _opacity.StartAt(withGroup ? original.Opacity : from.OpacityOnCanvas);
        _layer.StartAt(withGroup ? original.Layer : from.LayerOnCanvas);
        if (Placement is FreePlacement mine && original.Placement is FreePlacement its)
            mine.StartAt(withGroup ? its.Own : its.Alone, withGroup ? original.Pinned : from.IsPinnedOnCanvas);
    }

    /// <summary>Another of the same kind that looks the same. The copier puts it in its place.</summary>
    internal abstract Drawable CopyShape(Copier copier);

    /// <summary>An animation that needs it to be on the scene when it starts.</summary>
    private protected Animation MakeChange(string name, Action<Timing> change) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            change(timing);
            Stage.Animator.AfterPlay(() => Stage.Cast.CheckThere(this, timing.Start, "change"));
        });

    private void CheckLimits()
    {
        if (HasLimits) return;

        throw new InvalidOperationException(
            $"The {Description} has no limits, so there is no box around it. Give it some, such as x: (-5, 5)");
    }

    private Animation Enter(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            Stage.Cast.Enter(WithLabels, partly, timing);
            Stage.Animator.AfterPlay(() => Stage.Cast.CheckCarriersStay(WithLabels, timing.Start));
        });

    private Animation Leave(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make(
            $"{Name}.{name}",
            timing => Stage.Cast.Leave(this, partly, timing),

            // what is in it or on it may be told to go in the same Play, and then does so in its own way
            goesLast: this is Animate.Shapes.Group or ICanvas);

    private IEnumerable<Piece> OwnPieces(Mapping mapping) => OwnPieces().Select(piece => piece.Map(mapping));

    private static Appearance DrawPart(Appearance full, double fraction) => full with { Drawn = fraction };

    private static Appearance FadePart(Appearance full, double fraction) => full with { Opacity = fraction };
}

using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Geometry;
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

    /// <summary>With its middle at a point of a canvas or, if it follows something, wherever that is.</summary>
    private protected Drawable(ICanvas canvas, Point center, IFollowedPlace? follows = null)
    {
        Canvas = canvas;
        Properties = new Properties(Name, Stage.Clock);
        Placement = follows is null
            ? new FreePlacement(canvas, Properties, center)
            : new FollowingPlacement(canvas, follows);
        Presence = new Presence(this, Properties);
        IsForOnePicture = Stage.Clock.IsDrawing;
        _opacity = Properties.Add(nameof(Opacity), 1.0, double.Lerp, ValueChecks.CheckFromZeroToOne);
        _swelling = Properties.Add("Pulse", 1.0, double.Lerp, ValueChecks.CheckNotNegative);

        // there is nothing between two layers, so it changes at once
        _layer = Properties.Add(nameof(Layer), 0, (from, to, t) => t > 0 ? to : from);
    }

    /// <summary>
    /// Where its middle is now, in the coordinates of its canvas and after everything it and its groups have been
    /// through. Setting it puts the middle there. For a dot or a circle it is the point it was made at, and otherwise
    /// the middle of the box around the shape as it was made.
    /// </summary>
    /// <remarks>
    /// A shape that follows others cannot be moved, and throws. So does one that is to go to a point while its group
    /// moves, turns or grows, as it would end somewhere else.
    /// </remarks>
    public Point Center { get => Placement.Center; set => Placement.Free.SetCenter(value); }

    /// <summary>How far it has been turned, with its groups, in radians and anticlockwise.</summary>
    public double Angle { get => Placement.Angle; set => Placement.Free.SetAngle(value); }

    /// <summary>
    /// How many times larger it has become, with its groups. Dots grow too, and lines keep their width. Throws unless
    /// it is above 0.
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
    public Box Bounds => HasLimits
        ? Box.Around([.. PiecesOnScene().SelectMany(piece => piece.Extent)])
        : throw new InvalidOperationException(
            $"The {Description} has no limits, so there is no box around it. Give it some, such as x: (-5, 5)");

    internal ICanvas Canvas { get; }

    internal Stage Stage => Canvas.Stage;

    /// <summary>The group it is in, if any.</summary>
    internal Group? Group { get; private set; }

    /// <summary>
    /// Itself, and then whatever takes it along, from the inside outwards: its groups, its plane, and the groups of
    /// that.
    /// </summary>
    internal IEnumerable<Drawable> Carriers
    {
        get
        {
            for (var it = this; it is not null; it = it.Group ?? it.Canvas as Drawable) yield return it;
        }
    }

    /// <summary>What there is to see of it: itself, or the members of a group.</summary>
    internal virtual IEnumerable<Drawable> Leaves => [this];

    /// <summary>Whether there is a box around it.</summary>
    internal virtual bool HasLimits => true;

    /// <summary>Whether it was made in a function that draws, and is gone after that picture.</summary>
    internal bool IsForOnePicture { get; }

    internal Placement Placement { get; }

    internal Presence Presence { get; }

    /// <summary>How many times larger a Pulse makes it now. Everybody else sees the same Scale all the time.</summary>
    internal double Swelling => _swelling.Now;

    /// <summary>For messages. There may be thirty dots, so it says where this one is: Dot at (1, 2).</summary>
    internal string Description => $"{Name} {Placement.Description}";

    /// <summary>The point of the scene that stays where it is while this comes in with Grow.</summary>
    internal virtual Point GrowsFrom => Placement.CenterOnScene;

    /// <summary>Its opacity together with that of whatever it is in or on.</summary>
    internal double OpacityOnScene => Carriers.Aggregate(1.0, (product, carrier) => product * carrier.Opacity);

    /// <summary>Its layer together with those of its groups.</summary>
    internal int LayerOnCanvas => WithGroups.Sum(it => it.Layer);

    /// <summary>Itself if it is in no group.</summary>
    internal Drawable OutermostGroup => WithGroups.Last();

    private protected Properties Properties { get; }

    private IEnumerable<Drawable> WithGroups
    {
        get
        {
            for (var it = this; it is not null; it = it.Group) yield return it;
        }
    }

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

    /// <summary>What it looks like now, in its own coordinates, where its middle is (0, 0).</summary>
    internal abstract IReadOnlyList<Piece> OwnPieces();

    /// <summary>What it looks like when it has fully come in, in units of the scene.</summary>
    internal IEnumerable<Piece> PiecesOnScene() => Leaves.SelectMany(it => it.OwnPieces(it.Placement.OnScene));

    /// <summary>The same in the coordinates of its canvas.</summary>
    internal IEnumerable<Piece> PiecesOnCanvas() => Leaves.SelectMany(it => it.OwnPieces(it.Placement.OnCanvas));

    /// <summary>Changes over time whatever a function sets on it.</summary>
    internal Animation Change(Action set) => MakeChange(nameof(Change), timing => Properties.Change(set, timing));

    /// <summary>Puts it in a group, if it is in none yet.</summary>
    internal void Join(Group group, Carrier carrier)
    {
        Group = group;
        if (Placement is FreePlacement placement) placement.Join(carrier);
    }

    /// <summary>Throws unless a shape or the camera of this scene can go by where it is.</summary>
    internal void CheckCanBeFollowed(Stage stage)
    {
        if (Stage != stage) throw new ArgumentException($"The {Description} belongs to another scene");
        _ = Bounds; // throws if it has none
    }

    /// <summary>
    /// A copy as it is now, which is not on the scene. If its group is not copied too, the copy is in no group, and
    /// has what it had from that.
    /// </summary>
    internal Drawable Copy(Copier copier)
    {
        var copy = CopyShape(copier);
        var isAlone = Group is not null && !copier.Copies(Group);
        copy._opacity.StartAt(isAlone ? WithGroups.Aggregate(1.0, (product, it) => product * it.Opacity) : Opacity);
        copy._layer.StartAt(isAlone ? LayerOnCanvas : Layer);
        if (Placement is FreePlacement from && copy.Placement is FreePlacement to)
            to.StartAt(isAlone ? from.ToCanvas : from.Own, isAlone ? WithGroups.Any(it => it.Pinned) : Pinned);

        return copy;
    }

    /// <summary>Another of the same kind that looks the same. Copy puts it in its place.</summary>
    private protected abstract Drawable CopyShape(Copier copier);

    /// <summary>An animation that needs it to be on the scene when it starts.</summary>
    private protected Animation MakeChange(string name, Action<Timing> change) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            change(timing);
            Stage.Animator.AfterPlay(() => Stage.CheckThere(this, timing.Start, "change"));
        });

    private Animation Enter(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            Stage.Enter(this, partly, timing);
            Stage.Animator.AfterPlay(() => Stage.CheckCanvasStays(this, timing.Start));
        });

    private Animation Leave(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make(
            $"{Name}.{name}",
            timing => Stage.Leave(this, partly, timing),

            // what is in it or on it may be told to go in the same Play, and then does so in its own way
            goesLast: this is Animate.Group or ICanvas);

    private IEnumerable<Piece> OwnPieces(Mapping mapping) => OwnPieces().Select(piece => piece.Map(mapping));

    private static Appearance DrawPart(Appearance full, double fraction) => full with { Drawn = fraction };

    private static Appearance FadePart(Appearance full, double fraction) => full with { Opacity = fraction };
}

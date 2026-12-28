using System.Globalization;
using Covary.Animate.Drawing;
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

    private protected Drawable(ICanvas canvas, Point center)
    {
        Stage = canvas.Stage;
        Properties = new Properties(Name, Stage.Clock);
        Placement = new Placement(Properties, center);
        Presence = new Presence(this, Stage, Properties);
        _opacity = Properties.Add(nameof(Opacity), 1.0, double.Lerp, ValueChecks.CheckFromZeroToOne);
        _swelling = Properties.Add("Pulse", 1.0, double.Lerp, ValueChecks.CheckNotNegative);

        // there is nothing between two layers, so it changes at once
        _layer = Properties.Add(nameof(Layer), 0, (from, to, t) => t > 0 ? to : from);
    }

    /// <summary>
    /// Where its middle is now, in the coordinates of its canvas. Setting it puts the middle there. For a dot or a
    /// circle it is the point it was made at, and otherwise the middle of the box around the shape as it was made.
    /// </summary>
    public Point Center { get => Placement.Center; set => Placement.Center = value; }

    /// <summary>How far it has been turned about its middle, in radians and anticlockwise.</summary>
    public double Angle { get => Placement.Angle; set => Placement.Angle = value; }

    /// <summary>
    /// How many times larger it has become. Dots grow too, and lines keep their width. Throws unless it is above 0.
    /// </summary>
    public double Scale { get => Placement.Scale; set => Placement.Scale = value; }

    /// <summary>From 0, which cannot be seen, to 1. Throws if it is outside of that.</summary>
    public double Opacity { get => _opacity.Now; set => _opacity.Now = value; }

    /// <summary>Higher ones are drawn on top. Within a layer, whatever came last is on top.</summary>
    public int Layer { get => _layer.Now; set => _layer.Now = value; }

    /// <summary>
    /// The smallest box around it now, in units of the scene. The width of lines is left out, and so is how much of it
    /// is there while it comes or goes.
    /// </summary>
    public Box Bounds => SceneDrawing.FindBounds(this);

    internal Stage Stage { get; }

    internal Placement Placement { get; }

    internal Presence Presence { get; }

    /// <summary>How many times larger a Pulse makes it now. Everybody else sees the same Scale all the time.</summary>
    internal double Swelling => _swelling.Now;

    /// <summary>For messages. There may be thirty dots, so it says where this one is.</summary>
    internal string Description => string.Create(
        CultureInfo.InvariantCulture, $"The {Name} at ({Center.X:0.##}, {Center.Y:0.##})");

    /// <summary>The point of its own that stays where it is while it grows.</summary>
    internal virtual Point GrowsFrom => (0, 0);

    private protected Properties Properties { get; }

    private string Name => GetType().Name;

    /// <summary>Brings it in as a pen would: lines from their start, and a fill last. Throws if it is there.</summary>
    public Animation Draw() => Enter(nameof(Draw), DrawPart);

    /// <summary>Brings it in by letting it slowly appear. Throws if it is there already.</summary>
    public Animation FadeIn() => Enter(nameof(FadeIn), FadePart);

    /// <summary>
    /// Brings it in from a single point: its middle, or the tail of an arrow. Throws if it is there already.
    /// </summary>
    public Animation Grow() => Enter(nameof(Grow), (full, fraction) => full with { Grown = fraction });

    /// <summary>Lets it slowly disappear, and takes it off the scene. Throws if it is not there.</summary>
    public Animation FadeOut() => Leave(nameof(FadeOut), FadePart);

    /// <summary>Draw backwards, after which it is off the scene. Throws if it is not there.</summary>
    public Animation Erase() => Leave(nameof(Erase), DrawPart);

    /// <summary>Changes the opacity, from 0 to 1. Unlike with FadeOut, it stays on the scene at 0.</summary>
    public Animation FadeTo(double opacity)
    {
        ValueChecks.CheckFromZeroToOne(opacity, nameof(opacity));

        return MakeChange(nameof(FadeTo), timing => _opacity.ChangeTo(opacity, timing));
    }

    /// <summary>Takes its middle to a point in a straight line.</summary>
    public Animation MoveTo(Point center)
    {
        Point.CheckFlat(center, nameof(center));

        return MakeChange(nameof(MoveTo), timing => Placement.MoveTo(center, timing));
    }

    /// <summary>Moves it to the right by the X of the offset, and up by its Y.</summary>
    public Animation MoveBy(Point offset)
    {
        Point.CheckFlat(offset, nameof(offset));

        return MakeChange(nameof(MoveBy), timing => Placement.MoveBy(offset, timing));
    }

    /// <summary>
    /// Turns it anticlockwise by an angle in radians, about a point or about its middle. Only about its middle can it
    /// move at the same time.
    /// </summary>
    public Animation Rotate(double angle, Point? about = null)
    {
        ValueChecks.CheckFinite(angle, nameof(angle));
        if (about is { } pivot) Point.CheckFlat(pivot, nameof(about));

        return MakeChange(nameof(Rotate), timing => Placement.Rotate(angle, about, timing));
    }

    /// <summary>
    /// Makes it larger by a factor above 0, or smaller if that is below 1. The point stays where it is, or else its
    /// middle does.
    /// </summary>
    public Animation ScaleBy(double factor, Point? about = null)
    {
        ValueChecks.CheckPositive(factor, nameof(factor));
        if (about is { } pivot) Point.CheckFlat(pivot, nameof(about));

        return MakeChange(nameof(ScaleBy), timing => Placement.ScaleBy(factor, about, timing));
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

    /// <summary>Changes over time whatever a function sets on it.</summary>
    internal Animation Change(Action set) => MakeChange(nameof(Change), timing => Properties.Change(set, timing));

    /// <summary>An animation that needs it to be on the scene when it starts.</summary>
    private protected Animation MakeChange(string name, Action<Timing> change) =>
        Stage.Animator.Make($"{Name}.{name}", timing =>
        {
            change(timing);
            Stage.Animator.CheckAfterPlay(() => Presence.CheckThere(timing.Start, "change"));
        });

    private Animation Enter(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing => Presence.Enter(partly, timing));

    private Animation Leave(string name, Func<Appearance, double, Appearance> partly) =>
        Stage.Animator.Make($"{Name}.{name}", timing => Presence.Leave(partly, timing));

    private static Appearance DrawPart(Appearance full, double fraction) => full with { Drawn = fraction };

    private static Appearance FadePart(Appearance full, double fraction) => full with { Opacity = fraction };
}

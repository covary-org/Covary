using Covary.Numerics;
using Covary.Plots;

namespace Covary.Animate;

/// <summary>
/// A colour by its job. Blue is light on a dark background and deep on paper, so one script suits both. A
/// <see cref="PlotColor"/> can be used too, and is then exactly that colour in every <see cref="Theme"/>.
/// </summary>
public readonly struct SceneColor
{
    private readonly Shade? _shade;
    private readonly double _opacity;

    private SceneColor(Shade shade, double opacity = 1)
    {
        _shade = shade;
        _opacity = opacity;
    }

    /// <summary>
    /// The colour behind everything, for words on a filled shape and for shapes that hide what is behind them.
    /// </summary>
    public static SceneColor Background { get; } = new(new Role(theme => theme.Background));

    /// <summary>For whatever the scene is about.</summary>
    public static SceneColor Ink { get; } = new(new Role(theme => theme.Ink));

    /// <summary>For what is there to help, such as labels and axes.</summary>
    public static SceneColor Quiet { get; } = new(new Role(theme => theme.Quiet));

    /// <summary>For a grid.</summary>
    public static SceneColor Faint { get; } = new(new Role(theme => theme.Faint));

    public static SceneColor Blue { get; } = new(new Role(theme => theme.Blue));

    /// <summary>For fills. On paper it is too pale for a line or a word, so take Rust for those.</summary>
    public static SceneColor Apricot { get; } = new(new Role(theme => theme.Apricot));

    public static SceneColor Green { get; } = new(new Role(theme => theme.Green));

    public static SceneColor Rust { get; } = new(new Role(theme => theme.Rust));

    /// <summary>Close to Rust, so do not give both a meaning in one film.</summary>
    public static SceneColor Red { get; } = new(new Role(theme => theme.Red));

    private Shade Look => _shade ?? throw new InvalidOperationException(
        "This SceneColor is the default of its type, which is no colour. Use one with a name, such as SceneColor.Ink");

    /// <summary>
    /// An exact colour, the same in every theme, written as on a web page: # and two digits each for red, green and
    /// blue.
    /// </summary>
    public static SceneColor FromHex(string hex) => PlotColor.FromHex(hex);

    /// <summary>
    /// The same colour with this opacity, from 0, which cannot be seen, to 1. It takes the place of the one it had.
    /// </summary>
    public SceneColor WithOpacity(double opacity)
    {
        opacity = Easing.WithoutRounding(opacity);
        ValueChecks.CheckFromZeroToOne(opacity, nameof(opacity));

        return new SceneColor(Look, opacity);
    }

    /// <summary>
    /// Part of the way to another colour, in amounts of red, green, blue and opacity. A t of 0 gives this one, and 1
    /// the other. Throws if t is outside of that.
    /// </summary>
    public SceneColor Mix(SceneColor other, double t)
    {
        t = Easing.WithoutRounding(t);
        ValueChecks.CheckFromZeroToOne(t, nameof(t));

        // the colours themselves at the ends, so that something which has turned Red is equal to Red
        if (t == 0) return this;
        if (t == 1) return other;

        return new SceneColor(new Mixture(Look, other.Look, t), double.Lerp(_opacity, other._opacity, t));
    }

    public static implicit operator SceneColor(PlotColor color) => new(new Exact(color));

    /// <summary>
    /// A mix for a change over time. An easing can go past 1, which means nothing for a colour, so it stays at the end.
    /// </summary>
    internal static SceneColor Lerp(SceneColor from, SceneColor to, double t) => from.Mix(to, Math.Clamp(t, 0, 1));

    /// <summary>
    /// Part of the way to another colour, where there may be none. One that comes from nothing fades in.
    /// </summary>
    internal static SceneColor? Lerp(SceneColor? from, SceneColor? to, double t)
    {
        t = Math.Clamp(t, 0, 1);

        return (from, to) switch
        {
            ({ } a, { } b) => a.Mix(b, t),
            ({ } a, null) => t == 1 ? null : a.Faded(1 - t),
            (null, { } b) => t == 0 ? null : b.Faded(t),
            _ => null,
        };
    }

    /// <summary>The same colour with only a part of the opacity it has.</summary>
    internal SceneColor Faded(double part) => new(Look, _opacity * part);

    /// <summary>The same colour with another opacity, worked out from the one that it has.</summary>
    internal SceneColor WithOpacity(Func<double, double> change) => new(Look, change(_opacity));

    /// <summary>What it looks like in a theme.</summary>
    internal (PlotColor Color, double Opacity) In(Theme theme)
    {
        var (red, green, blue) = Look.In(theme);

        return (new PlotColor(ToByte(red), ToByte(green), ToByte(blue)), _opacity);

        static byte ToByte(double amount) => (byte)Math.Round(amount);
    }

    /// <summary>A colour without its opacity. Amounts are from 0 to 255, and only rounded once it is drawn.</summary>
    private abstract record Shade
    {
        public abstract (double Red, double Green, double Blue) In(Theme theme);
    }

    private sealed record Role(Func<Theme, PlotColor> Find) : Shade
    {
        public override (double Red, double Green, double Blue) In(Theme theme) => new Exact(Find(theme)).In(theme);
    }

    private sealed record Exact(PlotColor Color) : Shade
    {
        public override (double Red, double Green, double Blue) In(Theme theme) => (Color.R, Color.G, Color.B);
    }

    private sealed record Mixture(Shade From, Shade To, double T) : Shade
    {
        public override (double Red, double Green, double Blue) In(Theme theme)
        {
            var (from, to) = (From.In(theme), To.In(theme));

            return (
                double.Lerp(from.Red, to.Red, T),
                double.Lerp(from.Green, to.Green, T),
                double.Lerp(from.Blue, to.Blue, T));
        }
    }
}

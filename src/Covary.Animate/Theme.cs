using Covary.Numerics;
using Covary.Plots;

namespace Covary.Animate;

/// <summary>
/// What each <see cref="SceneColor"/> looks like, and how large words and lines are if nobody says. A new one is the
/// same as Night. To change one, write <c>Theme.Paper with { LineWidth = 6 }</c>.
/// </summary>
public sealed record Theme
{
    /// <summary>Light on dark blue. The default.</summary>
    public static Theme Night { get; } = new();

    /// <summary>The colours of the lessons on covary.org, on their background. For pages.</summary>
    public static Theme Paper { get; } = new()
    {
        Background = PlotColor.FromHex("#fffcf6"),
        Ink = PlotColor.Ink,
        Quiet = PlotColor.FromHex("#565c78"),
        Faint = PlotColor.FromHex("#dedbd3"),
        Blue = PlotColor.Blue,
        Apricot = PlotColor.Apricot,
        Green = PlotColor.Green,
        Rust = PlotColor.Rust,
        Red = PlotColor.FromHex("#b3261e"),
    };

    public PlotColor Background { get; init; } = PlotColor.FromHex("#141b30");

    public PlotColor Ink { get; init; } = PlotColor.FromHex("#e8e5dc");

    public PlotColor Quiet { get; init; } = PlotColor.FromHex("#b7c0d5");

    public PlotColor Faint { get; init; } = PlotColor.FromHex("#3c4a68");

    public PlotColor Blue { get; init; } = PlotColor.FromHex("#a9caff");

    public PlotColor Apricot { get; init; } = PlotColor.FromHex("#ffce98");

    public PlotColor Green { get; init; } = PlotColor.FromHex("#5fd3a8");

    public PlotColor Rust { get; init; } = PlotColor.FromHex("#f08a5d");

    public PlotColor Red { get; init; } = PlotColor.FromHex("#ff8088");

    /// <summary>The height of a line of text, in units of the scene. Throws unless it is above 0.</summary>
    public double TextSize
    {
        get;
        init { ValueChecks.CheckPositive(value, nameof(TextSize)); field = value; }
    } = 0.5;

    /// <summary>In 1080ths of the picture's height, so 4 is 4 pixels in a 1080p film. Throws unless above 0.</summary>
    public double LineWidth
    {
        get;
        init { ValueChecks.CheckPositive(value, nameof(LineWidth)); field = value; }
    } = 4;
}

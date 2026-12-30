using Covary.Numerics.Statistics;

namespace Covary.Numerics.Tests.Statistics;

/// <summary>Times until an event, written as in a textbook, where + marks a censored one, and random ones.</summary>
internal static class SurvivalSamples
{
    // made up, with ties between events, between censored times, and between both
    public static SurvivalTime[] First { get; } = Read("2 3 3 5 5+ 6+ 8 8+ 9 12+");
    public static SurvivalTime[] Second { get; } = Read("1 1 2 3+ 4 5 5 7");
    public static SurvivalTime[] Third { get; } = Read("4+ 6 8+ 10 10 13+");

    public static SurvivalTime[] Read(string times) =>
    [
        .. times.Split(' ').Select(time => time.EndsWith('+')
            ? SurvivalTime.CensoredAt(double.Parse(time[..^1]))
            : SurvivalTime.EventAt(double.Parse(time)))
    ];

    /// <summary>Whole times from 0, so that many are tied, of which about this share are censored.</summary>
    public static SurvivalTime[] Tied(Random random, int count, double censored) =>
    [
        .. Enumerable.Range(0, count).Select(_ => random.NextDouble() < censored
            ? SurvivalTime.CensoredAt(random.Next(12))
            : SurvivalTime.EventAt(random.Next(12)))
    ];

    /// <summary>Events at a rate of 1, so S(t) is exp(-t), and censored at a rate of 1/2, which is a third.</summary>
    public static SurvivalTime[] Exponential(Random random, int count) =>
    [
        .. Enumerable.Range(0, count).Select(_ =>
        {
            var time = -Math.Log(1 - random.NextDouble());
            var end = -2 * Math.Log(1 - random.NextDouble());

            return time <= end ? SurvivalTime.EventAt(time) : SurvivalTime.CensoredAt(end);
        })
    ];

    public static SurvivalTime[] InUnits(SurvivalTime[] times, double unit) =>
    [
        .. times.Select(subject => subject.IsEvent
            ? SurvivalTime.EventAt(subject.Time * unit)
            : SurvivalTime.CensoredAt(subject.Time * unit))
    ];
}

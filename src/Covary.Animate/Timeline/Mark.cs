namespace Covary.Animate.Timeline;

/// <summary>A moment of the film that has a name.</summary>
/// <param name="Time">When it is.</param>
/// <param name="Name">What it is called. No other mark of the film has the same name.</param>
/// <param name="Narration">What is said from here on. Null if nothing is.</param>
internal sealed record Mark(Moment Time, string Name, string? Narration);

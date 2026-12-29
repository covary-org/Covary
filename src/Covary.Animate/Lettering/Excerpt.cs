namespace Covary.Animate.Lettering;

/// <summary>Some words of a text, in the coordinates of its typesetting, where a line is 1 high.</summary>
/// <param name="Words">What they say.</param>
/// <param name="Numbers">The numbers of their letters among those of the text, from the first to the last.</param>
/// <param name="Box">The room that they take: as high as their lines, and as wide as their letters.</param>
internal sealed record Excerpt(string Words, IReadOnlyList<int> Numbers, Box Box);

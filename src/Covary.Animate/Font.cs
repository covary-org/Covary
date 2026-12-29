namespace Covary.Animate;

/// <summary>
/// How letters look. All of them come with Covary, so a film looks the same on every computer. A line of one size is as
/// high in each, and so are its capital letters.
/// </summary>
public enum Font
{
    /// <summary>Inter, which is easy to read at any size.</summary>
    Regular,

    /// <summary>Inter Bold, for titles and the head of a table.</summary>
    Bold,

    /// <summary>
    /// JetBrains Mono, whose letters and spaces all have one width, so that the lines of a program stay in columns.
    /// </summary>
    Code,
}

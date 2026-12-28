namespace Covary.Animate.Preview;

/// <summary>
/// The file with the script. When it has been saved with a mistake in it, dotnet watch leaves the program as it was, and
/// this is how the page can say so.
/// </summary>
/// <param name="path">Where it is. If that is null, or if it cannot be read, nobody will know that it has changed.</param>
internal sealed class SourceFile(string? path)
{
    private volatile string? _codeThatRan = ReadCode(path);

    /// <summary>Whether the code is another one than when the script ran.</summary>
    public bool HasChanged => ReadCode(path) is { } code && code != _codeThatRan;

    /// <summary>The script starts again, with the code that is in the file now.</summary>
    public void NoteRun() => _codeThatRan = ReadCode(path);

    // dotnet watch does nothing either when only a comment or an empty line has changed
    private static string? ReadCode(string? path)
    {
        if (path is null) return null;

        try
        {
            var lines = File.ReadLines(path).Select(line => line.Trim());

            return string.Join('\n', lines.Where(line => line != "" && !line.StartsWith("//")));
        }
        catch (IOException)
        {
            // an editor may be writing it at this moment
            return null;
        }
    }
}

namespace Covary.Animate.Preview;

/// <summary>
/// The file with the script. If it is saved with a mistake in it, dotnet watch leaves the program as it was, and this
/// is how the page can say so.
/// </summary>
/// <param name="path">Where it is. If it is null or cannot be read, nobody will know of a change.</param>
internal sealed class SourceFile(string? path)
{
    private volatile string? _codeThatRan = ReadCode(path);

    /// <summary>Whether the code is another one than when the script ran.</summary>
    public bool HasChanged => ReadCode(path) is { } code && code != _codeThatRan;

    /// <summary>The script starts again, with the code that is in the file now.</summary>
    public void NoteRun() => _codeThatRan = ReadCode(path);

    // when only a comment has changed, dotnet watch may leave the program as it is, and then nothing is out of date
    private static string? ReadCode(string? path)
    {
        if (path is null) return null;

        try
        {
            // an editor can save the file meanwhile. On Windows it could not if nothing were said here
            using var file = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var text = new StreamReader(file);
            var lines = text.ReadToEnd().ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim());

            return string.Join(
                '\n', lines.Where(line => line != "" && !line.StartsWith("//", StringComparison.Ordinal)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // an editor may be replacing it at this moment, or it belongs to somebody else
            return null;
        }
    }
}

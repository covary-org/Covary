using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;

namespace Covary.Animate.Saving;

/// <summary>
/// The program ffmpeg while it is running. It reads what is written to it, and what it complains about becomes an
/// exception.
/// </summary>
[UnsupportedOSPlatform("browser")]
internal sealed class Ffmpeg : IDisposable
{
    // the last lines say what went wrong. There can be one for each picture before that
    private const int LinesInMessage = 5;

    private readonly Process _process;
    private readonly Task<string> _complaints;

    private Ffmpeg(Process process)
    {
        _process = process;

        // read all the time, as it would stop and wait if nobody did
        _complaints = process.StandardError.ReadToEndAsync();
    }

    /// <summary>The path of the program that is installed here. Throws if there is none.</summary>
    /// <param name="folders">Where to look: the PATH of this computer, as a list.</param>
    public static string Find(string? folders)
    {
        // not left to Process, which would also take one from the folder that the script happens to be started in
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var path = (folders ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);

        return path ?? throw new FileNotFoundException(
            $"A video needs the program ffmpeg, which was not found. {HowToInstall} and open a new terminal, or save "
            + "to a path that ends in / for a folder of pictures, which needs nothing");
    }

    /// <summary>Starts it. Throws if that is not possible.</summary>
    public static Ffmpeg Start(string program, IReadOnlyList<string> arguments)
    {
        // as a list, so no shell reads them and any character is allowed
        var start = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };

        try
        {
            return new Ffmpeg(Process.Start(start)!);
        }
        catch (Win32Exception error)
        {
            throw new IOException($"{program} could not be started: {error.Message}", error);
        }
    }

    private static string HowToInstall =>
        OperatingSystem.IsMacOS() ? "Install it with brew install ffmpeg"
        : OperatingSystem.IsWindows() ? "Install it with winget install ffmpeg"
        : "Install the package ffmpeg, such as with sudo apt install ffmpeg";

    /// <summary>Hands it some bytes, and waits until it has taken them. Throws if it has stopped.</summary>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        try
        {
            _process.StandardInput.BaseStream.Write(bytes);
        }
        catch (IOException)
        {
            throw Failure("stopped before it had all pictures");
        }
    }

    /// <summary>Says that there is nothing more, and waits until it is done. Throws if it failed.</summary>
    public void Finish()
    {
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
            throw Failure("stopped before it had all pictures");
        }

        _process.WaitForExit();
        if (_process.ExitCode != 0) throw Failure("could not write the video");
    }

    /// <summary>Stops it if it is still running.</summary>
    public void Dispose()
    {
        if (!_process.HasExited)
        {
            // what is in the PATH can be a small program that starts the real one, as with Chocolatey on Windows
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
        }

        _process.Dispose();
    }

    private IOException Failure(string what)
    {
        // it closed its input, so it is about to end if it has not yet
        _process.WaitForExit();
        var lines = _complaints.GetAwaiter().GetResult()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var reason = lines.Length == 0 ? "nothing" : string.Join('\n', lines.TakeLast(LinesInMessage));

        return new IOException($"ffmpeg {what} (exit code {_process.ExitCode}). It said: {reason}");
    }
}

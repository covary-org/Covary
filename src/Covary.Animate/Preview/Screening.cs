using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;

namespace Covary.Animate.Preview;

/// <summary>Shows one film at a time in the browser, from the first Preview until the program is stopped.</summary>
[UnsupportedOSPlatform("browser")]
internal static class Screening
{
    // a page that waits for the script looks for it four times a second
    private static readonly TimeSpan TimeForAnOpenPage = TimeSpan.FromSeconds(0.7);

    private static Projector? _projector;

    /// <summary>Opens a page in the browser. The tests put something else here, so that none of them can.</summary>
    public static Action<string> OpenPage { get; set; } = StartBrowser;

    /// <summary>Shows a film, and never comes back.</summary>
    /// <param name="scene">The film.</param>
    /// <param name="scriptPath">The file that it is written in, if anybody knows.</param>
    [DoesNotReturn]
    public static void Show(Scene scene, string? scriptPath)
    {
        if (HotReload.Program.HaveBegun)
        {
            _projector!.Show(scene);
            HotReload.Program.StayUntilNextChange();
        }

        var script = new SourceFile(scriptPath);
        using var server = PreviewServer.Listen(AppContext.BaseDirectory);
        var projector = _projector = new Projector(server.Host, script, scene);
        _ = server.Serve(projector.AnswerTo);

        var address = $"http://{server.Host}/";
        Console.WriteLine($"The film is at {address} until you press Ctrl+C");
        if (!projector.IsAskedWithin(TimeForAnOpenPage)) OpenPage(address);

        HotReload.Program.RunAfterEachChange(
            onStart: script.NoteRun,
            onFailure: mistake =>
            {
                // as .NET says it when a program has just been started
                Console.Error.WriteLine($"Unhandled exception. {mistake}");
                projector.Report($"It has stopped: {mistake.Message}");
            });
    }

    private static void StartBrowser(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            Console.WriteLine("No browser could be started here, so please open that address yourself");
        }
    }
}

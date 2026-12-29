using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using Covary.Animate.Preview;

[assembly: MetadataUpdateHandler(typeof(HotReload))]

namespace Covary.Animate.Preview;

/// <summary>
/// Hears of it when dotnet watch puts new code into the program while it runs, which it does if it can. Code that is
/// over already would never run again by itself, and that is nearly all of a script.
/// </summary>
internal static class HotReload
{
    /// <summary>The runs of this program.</summary>
    public static Reruns Program { get; } = new(RunMain);

    /// <summary>.NET finds this method by its name, and calls it after each change.</summary>
    public static void UpdateApplication(Type[]? _) => Program.NoteChange();

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A trimmed program cannot be changed")]
    private static void RunMain()
    {
        var main = Assembly.GetEntryAssembly()!.EntryPoint!;
        var arguments = ArgumentsFor(main, Environment.GetCommandLineArgs());
        main.Invoke(null, BindingFlags.DoNotWrapExceptions, binder: null, arguments, culture: null);
    }

    /// <summary>What Main got when the program was started, if it takes anything.</summary>
    /// <param name="main">The one of the program.</param>
    /// <param name="commandLine">The program and, after it, what it was started with.</param>
    internal static object[] ArgumentsFor(MethodBase main, string[] commandLine) =>
        main.GetParameters().Length == 0 ? [] : [commandLine[1..]];
}

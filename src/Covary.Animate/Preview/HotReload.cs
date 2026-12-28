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
        object[] arguments = main.GetParameters().Length == 0 ? [] : [Environment.GetCommandLineArgs()[1..]];
        main.Invoke(null, BindingFlags.DoNotWrapExceptions, binder: null, arguments, culture: null);
    }
}

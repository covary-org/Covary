using System.Text.Json;
using System.Text.Json.Serialization;

namespace Covary.Animate.Preview;

/// <summary>What the page has to know about a film, apart from its pictures. It is sent as JSON.</summary>
/// <param name="Id">No other film has the same, so the page sees when there is a new one.</param>
/// <param name="Program">The name of the program that made it.</param>
/// <param name="End">When it ends, in seconds.</param>
/// <param name="Width">In units of the scene.</param>
/// <param name="Height">In units of the scene.</param>
/// <param name="Marks">The moments with a name, from the first to the last.</param>
/// <param name="Colors">Those of its theme that the page uses, such as #141b30, by the name that they have there.</param>
/// <param name="Waiting">Why this is not the film that the script would give now. Null if it is.</param>
internal sealed record FilmDescription(
    string Id,
    string Program,
    double End,
    double Width,
    double Height,
    IReadOnlyList<MarkDescription> Marks,
    IReadOnlyDictionary<string, string> Colors,
    string? Waiting)
{
    public string ToJson() => JsonSerializer.Serialize(this, DescriptionJson.Default.FilmDescription);
}

/// <summary>A mark, with its time in seconds.</summary>
internal sealed record MarkDescription(double Time, string Name, string? Narration);

/// <summary>Written by the compiler, so that it also works in a program that has been trimmed.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(FilmDescription))]
internal sealed partial class DescriptionJson : JsonSerializerContext;

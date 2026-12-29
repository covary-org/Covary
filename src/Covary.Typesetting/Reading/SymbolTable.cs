using System.Collections.Frozen;

namespace Covary.Typesetting.Reading;

/// <summary>The class of each sign, and the command for it, from symbols.txt.</summary>
internal static class SymbolTable
{
    // an integral is a large sign too, but its limits stay beside it
    private sealed record Entry(int Character, AtomClass Class, bool IsLarge, bool HasLimits);

    private static readonly FrozenDictionary<string, Entry> ByCommand;
    private static readonly FrozenDictionary<int, Entry> ByCharacter;

    static SymbolTable()
    {
        var (byCommand, byCharacter) = (new Dictionary<string, Entry>(), new Dictionary<int, Entry>());
        using var stream = typeof(SymbolTable).Assembly.GetManifestResourceStream("symbols.txt")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            // such as "< relation lt". The line for the sign # is the only one with # that is no comment
            var words = line.Split(' ');
            if (words is [""] or ["#"] or ["#", not "ordinary", ..]) continue;

            var kind = words[1];
            var entry = new Entry(
                char.ConvertToUtf32(words[0], 0),
                kind == "integral" ? AtomClass.Operator : Enum.Parse<AtomClass>(kind, ignoreCase: true),
                IsLarge: kind is "operator" or "integral",
                HasLimits: kind == "operator");
            byCharacter.TryAdd(entry.Character, entry);
            foreach (var command in words.Skip(2)) byCommand.Add(command, entry);
        }

        (ByCommand, ByCharacter) = (byCommand.ToFrozenDictionary(), byCharacter.ToFrozenDictionary());
    }

    public static IEnumerable<string> Commands => ByCommand.Keys;

    /// <summary>
    /// The sign for a command, which is written without its backslash, or null if it is not for a sign.
    /// </summary>
    public static Node? Find(string command) => ByCommand.TryGetValue(command, out var entry) ? ToNode(entry) : null;

    /// <summary>
    /// What a character is when it is typed. Letters, and any other that is not in the list, are ordinary.
    /// </summary>
    public static Node Find(int character)
    {
        // a keyboard has a hyphen, a raised star and a colon, where mathematics has a minus, an operation and a ratio
        var meant = character switch
        {
            '-' => 0x2212,
            '*' => 0x2217,
            ':' => 0x2236,
            _ => character,
        };

        return ByCharacter.TryGetValue(meant, out var entry) ? ToNode(entry) : new Symbol(meant, AtomClass.Ordinary);
    }

    private static Node ToNode(Entry entry) => entry.IsLarge
        ? new LargeOperator(entry.Character, entry.HasLimits)
        : new Symbol(entry.Character, entry.Class);
}

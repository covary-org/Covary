using System.Text.RegularExpressions;
using Markdig.Extensions.Mathematics;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Covary.Site.Shared.Prose;

/// <summary>
/// The numbers of the equations and figures of one page. An equation whose name starts with eq-, as in $$ {#eq-mean},
/// gets the next number, and so does a csharp block whose name starts with fig-. In the text, @eq-mean becomes a link
/// that says Equation 1.
/// </summary>
internal sealed class Numbering
{
    private readonly Dictionary<string, int> _numbers = [];

    public Numbering(MarkdownDocument document)
    {
        var (equations, figures) = (0, 0);
        foreach (var node in document.Descendants())
        {
            if (node.TryGetAttributes()?.Id is not { } name || !IsName(name)) continue;

            // a name that is there twice is a mistake already, and keeps its first number
            if (node is MathBlock or MathInline && name.StartsWith("eq-")) _numbers.TryAdd(name, ++equations);
            else if (node is FencedCodeBlock { Info: "csharp" } && name.StartsWith("fig-"))
                _numbers.TryAdd(name, ++figures);
        }
    }

    /// <summary>The number of an equation or a figure, or null if it has none.</summary>
    public int? Of(MarkdownObject node) =>
        node.TryGetAttributes()?.Id is { } name && _numbers.TryGetValue(name, out var number) ? number : null;

    /// <summary>What would give a wrong number, or none, without a warning.</summary>
    public static IEnumerable<(MarkdownObject Place, string Message)> Check(MarkdownDocument document)
    {
        foreach (var node in document.Descendants())
        {
            if (node.TryGetAttributes() is not { } attributes) continue;

            // a heading gets its name from its words, so ## Fig-leaves is fine
            if (node is not HeadingBlock && CheckName(node, attributes.Id ?? "") is { } wrongName)
                yield return (node, wrongName);
            if (node is FencedCodeBlock { Info: "csharp" })
            {
                foreach (var (key, value) in attributes.Properties ?? [])
                {
                    if (CheckCaption(attributes.Id ?? "", key, value) is { } wrongCaption)
                        yield return (node, wrongCaption);
                }
            }
        }
    }

    private static string? CheckName(MarkdownObject node, string name)
    {
        if (!Regex.IsMatch(name, "^(eq|eqn|equation|fig|figure)[^A-Za-z0-9]", RegexOptions.IgnoreCase)) return null;
        if (!IsName(name)) return $"#{name} gets no number. Write a name such as #eq-mean or #fig-lines";
        if (name.StartsWith("eq-") && node is not (MathBlock or MathInline))
            return $"#{name} is not on an equation. Put it right after the $$, or start the name with something else";
        if (name.StartsWith("fig-") && node is not FencedCodeBlock { Info: "csharp" })
            return $"#{name} is not on a csharp block, so start the name with something else";
        return null;
    }

    private static string? CheckCaption(string name, string key, string? value)
    {
        if (key != "caption") return $"{key} does nothing here. Write a caption as caption=\"...\", with the quotes";
        if (!name.StartsWith("fig-")) return "a caption needs a name that starts with fig-, as in #fig-lines";
        if (string.IsNullOrWhiteSpace(value)) return "this caption has no words";
        if (Regex.IsMatch(value, @"\$(?!\d)|@(eq|fig)-"))
            return "a caption is plain words, without equations or references";
        return null;
    }

    /// <summary>Why an equation would have a number that the site does not know, or null if it has none.</summary>
    public static string? CheckTex(string tex)
    {
        var environment = Regex.Match(tex, @"\\begin\{(align|alignat|gather|equation)\}");
        if (environment.Success)
            return $"{environment.Value} numbers its own lines. Write \\begin{{aligned}}, or leave it out";

        return Regex.IsMatch(tex, @"\\tag(?![A-Za-z])")
            ? "the site writes the numbers. Leave out \\tag, and name the equation, as in $$ {#eq-mean}"
            : null;
    }

    private static bool IsName(string name) => Regex.IsMatch(name, "^(eq|fig)(-[A-Za-z0-9]+)+$");

    /// <summary>Turns each @eq-mean and @fig-lines into a link.</summary>
    /// <returns>The references to something that is not on the page, which stay as they are.</returns>
    public IReadOnlyList<(MarkdownObject Place, string Message)> WriteReferences(MarkdownDocument document)
    {
        var mistakes = new List<(MarkdownObject, string)>();
        foreach (var words in document.Descendants<LiteralInline>().ToList())
        {
            WriteReferences(words, mistakes);
        }

        return mistakes;
    }

    private void WriteReferences(LiteralInline words, List<(MarkdownObject, string)> mistakes)
    {
        var text = words.Content.ToString();
        var from = 0;
        var parts = new List<Inline>();

        // not in the middle of a word, such as an email address. What is almost a reference is a mistake
        const string pattern = @"(?<!\w)@((?:eq|eqn|equation|fig|figure)[-:_](?:[\w:.-]*\w)?)";
        foreach (Match reference in Regex.Matches(text, pattern, RegexOptions.IgnoreCase))
        {
            // \@ stands for itself
            if (reference.Index == 0 && words.IsFirstCharacterEscaped) continue;

            // Markdig can read _ as the start of emphasis, and then it is not in these words
            var isAtTheEnd = reference.Index + reference.Length == text.Length;
            var rest = isAtTheEnd && words.NextSibling is LiteralInline next ? next.Content.ToString() : "";
            var name = reference.Groups[1].Value + (rest.StartsWith('_') ? rest : "");

            if (!_numbers.TryGetValue(name, out var number))
            {
                var kind = name.StartsWith("eq", StringComparison.OrdinalIgnoreCase) ? "equation" : "figure";
                mistakes.Add((words, $"this page has no {kind} called #{name}"));
                continue;
            }
            if (words.FindParentOfType<LinkInline>().Any())
            {
                mistakes.Add((words, $"@{name} becomes a link, so it cannot be in the words of another one"));
                continue;
            }

            var link = new LinkInline { Url = $"#{name}", Line = words.Line };
            link.AppendChild(new LiteralInline($"{(name.StartsWith("eq-") ? "Equation" : "Figure")} {number}"));

            parts.Add(new LiteralInline(text[from..reference.Index]) { Line = words.Line });
            parts.Add(link);
            from = reference.Index + reference.Length;
        }

        if (parts.Count == 0) return;
        parts.Add(new LiteralInline(text[from..]) { Line = words.Line });

        // not with InsertBefore, after which Descendants does not find every part
        Inline last = words;
        foreach (var part in parts)
        {
            last.InsertAfter(part);
            last = part;
        }
        words.Remove();
    }
}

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
            if (node.TryGetAttributes()?.Id is not { } name) continue;

            // a name that is there twice is a mistake already, and keeps its first number
            if (node is MathBlock or MathInline && name.StartsWith("eq-")) _numbers.TryAdd(name, ++equations);
            else if (node is FencedCodeBlock { Info: "csharp" } && name.StartsWith("fig-"))
                _numbers.TryAdd(name, ++figures);
        }
    }

    /// <summary>The number of an equation or a figure, or null if it has none.</summary>
    public int? Of(MarkdownObject node) =>
        node.TryGetAttributes()?.Id is { } name && _numbers.TryGetValue(name, out var number) ? number : null;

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

        // not in the middle of a word, such as an email address
        foreach (Match reference in Regex.Matches(text, @"(?<!\w)@((?:eq|fig)(?:-[A-Za-z0-9]+)+)"))
        {
            // \@ stands for itself
            if (reference.Index == 0 && words.IsFirstCharacterEscaped) continue;

            var name = reference.Groups[1].Value;
            if (!_numbers.TryGetValue(name, out var number))
            {
                var kind = name.StartsWith("eq-") ? "equation" : "figure";
                mistakes.Add((words, $"this page has no {kind} called #{name}"));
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

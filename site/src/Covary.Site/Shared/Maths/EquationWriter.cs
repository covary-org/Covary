using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Acornima.Ast;
using Jint;
using Jint.Native;
using Jint.Runtime;
using Markdig.Extensions.Mathematics;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Covary.Site.Shared.Maths;

/// <summary>
/// Writes an equation as HTML, with MathML for a screen reader. KaTeX does the work. It is JavaScript, and Jint runs it
/// here, while the site is built, so that a browser does not have to.
/// </summary>
public sealed class EquationWriter
{
    // KaTeX warns about some mistakes in a console or in red on the page, where nobody would look. Here they throw
    private const string RenderScript = """
        katex.renderToString(tex, {
            displayMode,
            macros: { ...macros }, // a copy, because \gdef in one equation would add to it
            strict: (code, message, token) => {
                // LaTeX ignores a \\ outside aligned, but between $$ an author means a new line
                if (code === 'newLineInDisplayMode') return 'ignore';
                throw new katex.ParseError(message, token);
            },
            // asked about commands that load or link to something, such as \href and \includegraphics
            trust: ({ command }) => { throw new katex.ParseError(command + ' does not work here'); }
        })
        """;

    // reading the script takes longer than running it, so every engine shares the result
    private static readonly Prepared<Script> Katex =
        Engine.PrepareScript(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "katex.min.js")));

    /// <summary>What each short name stands for, such as \mathbf{x} for \vx.</summary>
    public static readonly IReadOnlyDictionary<string, string> Macros =
        ReadMacros(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "macros.tex")));

    private readonly Engine _engine = new Engine()
        .Execute(Katex)
        .Execute($"const macros = {JsonSerializer.Serialize(Macros)};");

    /// <param name="number">What to write in brackets beside the equation, if it has a number.</param>
    /// <exception cref="EquationException">KaTeX cannot read the equation.</exception>
    public string Write(MathInline equation, int? number = null) => WithName(
        equation,
        Write(
            WithNumber(equation.Content.ToString(), number),
            onItsOwn: equation.DelimiterCount == 2,
            line: equation.Line + 1));

    /// <inheritdoc cref="Write(MathInline, int?)" />
    public string Write(MathBlock equation, int? number = null) => WithName(
        equation,
        Write(WithNumber(equation.Lines.ToString(), number), onItsOwn: true, line: equation.Line + 2));

    /// <param name="tex">The equation without its dollars, such as \sigma^2.</param>
    /// <param name="onItsOwn">Whether it is in the middle of a line of its own.</param>
    /// <param name="line">Where the TeX starts in its file, for a mistake. That is below the $$ of a block.</param>
    public string Write(string tex, bool onItsOwn, int line = 1)
    {
        try
        {
            return _engine.SetValue("tex", tex).SetValue("displayMode", onItsOwn).Evaluate(RenderScript).AsString();
        }
        catch (JavaScriptException problem)
        {
            var message = problem.Error.Get("rawMessage").ToString();
            if (FindMistake(problem.Error, tex) is not { } position)
                throw new EquationException($"{message}, somewhere in this equation", line);

            throw new EquationException(message, line + tex[..position].Count(character => character == '\n'));
        }
    }

    /// <summary>
    /// Where in the equation the mistake is, or null if KaTeX does not say. For a mistake inside a short name, KaTeX
    /// counts from the start of what the name stands for, and not from the start of the equation.
    /// </summary>
    private static int? FindMistake(JsValue error, string tex)
    {
        if (!error.Get("position").IsNumber()) return null;

        var start = TypeConverter.ToInt32(error.Get("position"));
        var end = start + TypeConverter.ToInt32(error.Get("length"));
        if (end > tex.Length) return null;

        // the full message ends with the mistake, underlined, and up to 15 characters on each side of it
        var shown = error.Get("message").ToString().Replace("\u0332", "").TrimEnd('\u2026');
        var here = tex[Math.Max(0, start - 15)..Math.Min(tex.Length, end + 15)];
        return shown.EndsWith(here, StringComparison.Ordinal) ? start : null;
    }

    /// <param name="lines">Each is empty, a comment, or \newcommand with its name and what it stands for.</param>
    public static IReadOnlyDictionary<string, string> ReadMacros(IEnumerable<string> lines)
    {
        var macros = new Dictionary<string, string>();
        foreach (var line in lines.Where(line => line != "" && !line.StartsWith('%')))
        {
            // KaTeX counts #1 and #2 by itself, so it does not need the number between [ and ]
            var parts = Regex.Match(line, @"^\\newcommand\{(\\[A-Za-z]+)\}(\[\d\])?\{(.+)\}$");
            var isClosed = line.Count(character => character == '{') == line.Count(character => character == '}');
            if (!parts.Success || !isClosed || !macros.TryAdd(parts.Groups[1].Value, parts.Groups[3].Value))
                throw new FormatException($"macros.tex cannot have this line, or has the name twice: {line}");
        }

        return macros;
    }

    /// <summary>At the start, because at the end it would show up in the message about a missing brace.</summary>
    private static string WithNumber(string tex, int? number) => number is null ? tex : $@"\tag{{{number}}}{tex}";

    /// <summary>Adds the name that a link can point to, from {#name} after $$.</summary>
    private static string WithName(MarkdownObject equation, string html) =>
        equation.TryGetAttributes()?.Id is { } id
            ? html.Insert("<span".Length, $" id=\"{WebUtility.HtmlEncode(id)}\"")
            : html;
}

/// <param name="line">The line of the Markdown, counted from 1.</param>
internal sealed class EquationException(string message, int line) : Exception(message)
{
    public int Line => line;
}

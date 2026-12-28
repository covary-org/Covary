using System.Diagnostics;
using Covary.Lessons;
using Covary.Site.Learn.Parts;
using Covary.Site.Shared;
using Covary.Site.Shared.Maths;
using Covary.Site.Shared.Prose;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Covary.Site.Learn;

/// <summary>Makes each lesson ready for its page: writes its equations, runs its code and follows its links.</summary>
/// <param name="createLesson">Gives the compiled code of a file, by the name of the file.</param>
internal sealed class LessonBuilder(
    ContentFolder content,
    Contents contents,
    Func<string, Lesson> createLesson,
    EquationWriter equations,
    PageWriter writer)
{
    private readonly List<Mistake> _mistakes = [];

    /// <summary>What to fix in the lessons so far.</summary>
    public IReadOnlyList<Mistake> Mistakes => _mistakes;

    /// <param name="published">The files that get a page, which a link can lead to.</param>
    public void Prepare(MarkdownFile file, IReadOnlySet<MarkdownFile> published)
    {
        _mistakes.AddRange(file.WriteEquations(equations));
        RunCode(file);
        FollowLinks(file, published);
    }

    /// <summary>Puts what each csharp block showed below its code.</summary>
    private void RunCode(MarkdownFile file)
    {
        if (TryRun(file, chosen: [], "") is not { } done) return;

        CheckSliders(file, done);

        var steps = done.ToDictionary(step => step.Line);
        var blocks = file.Document
            .Descendants<FencedCodeBlock>()
            .Where(block => block.Info == "csharp" && MarkdownRules.IsClosed(block))
            .ToList();

        foreach (var block in blocks)
        {
            // Markdig counts from 0 and starts at the backticks, so the code starts two lines later
            if (steps.TryGetValue(block.Line + 2, out var step)) Replace(file, block, step, CanChange(step));
            else Report(file, block, "this code did not run. Start its ``` at the left edge");
        }
        CheckFSharp(file);

        // a slider runs the whole lesson again, and what comes after it can use its value
        bool CanChange(LessonStep step) => done.Any(other => other.Line <= step.Line && other.Sliders.Count > 0);
    }

    /// <summary>Moves each slider to its ends, so that a reader does not find that the code fails there.</summary>
    private void CheckSliders(MarkdownFile file, IReadOnlyList<LessonStep> steps)
    {
        SliderRange[] sliders = [.. steps.SelectMany(step => step.Sliders)];
        foreach (var (i, slider) in sliders.Index())
        {
            foreach (var end in new[] { slider.From, slider.To })
            {
                var chosen = sliders.Select((other, j) => i == j ? end : other.Start);
                var place = $"with {slider.Label} at {end}, ";
                if (TryRun(file, [.. chosen], place) is not { } moved) continue;

                // the page keeps the sliders that it was built with, and gives them their values in that order
                foreach (var (now, before) in moved.Zip(steps))
                {
                    if (!now.Sliders.SequenceEqual(before.Sliders))
                        _mistakes.Add(new Mistake(file.Name, now.Line, $"{place}this block has other sliders"));
                }
            }
        }
    }

    /// <summary>What each block showed, or null after a mistake.</summary>
    private IReadOnlyList<LessonStep>? TryRun(MarkdownFile file, IReadOnlyList<double> chosen, string place)
    {
        var lesson = createLesson(file.Name);
        try
        {
            lesson.Run(chosen);
            return lesson.Steps;
        }
        catch (Exception problem)
        {
            var line = FindLine(problem) ?? lesson.Steps[^1].Line;
            _mistakes.Add(new Mistake(file.Name, line, place + problem.Message));
            return null;
        }
    }

    /// <summary>The line of the Markdown that threw, even if the exception comes from inside the library.</summary>
    private static int? FindLine(Exception problem) => new StackTrace(problem, fNeedFileInfo: true)
        .GetFrames()
        .FirstOrDefault(frame => frame.GetFileName()?.EndsWith(".md") ?? false)
        ?.GetFileLineNumber();

    private void Replace(MarkdownFile file, FencedCodeBlock block, LessonStep step, bool canChange)
    {
        if (file.NumberOf(block) is not null && step.Html == "")
            Report(file, block, "this figure shows nothing. Its name starts with fig-, so it gets a number");

        if (MarkdownRules.IsBeside(block))
        {
            if (step.Html == "" && step.Sliders.Count == 0)
                Report(file, block, "this shows nothing, so no words can go beside it");
            PutWordsBeside(file, block);
        }

        var fsharp = MarkdownRules.IsHidden(block) ? null : FSharpBelow(block);
        (string, object)[] both = fsharp is null ? [] : [(nameof(CodeStep.FSharp), fsharp)];

        MarkdownFile.Replace(block, writer.Write<CodeStep>(
        [
            (nameof(CodeStep.Block), block),
            (nameof(CodeStep.Step), step),
            (nameof(CodeStep.File), file),
            (nameof(CodeStep.CanChange), canChange),
            .. both,
        ]));
        fsharp?.Parent!.Remove(fsharp);
    }

    /// <summary>
    /// Puts what the block showed in one column, and the words below it in another. They go up to the next heading,
    /// code block or details. An fsharp hidden block does not count, because the page leaves it out.
    /// </summary>
    private void PutWordsBeside(MarkdownFile file, FencedCodeBlock block)
    {
        var parent = block.Parent!;
        var place = parent.IndexOf(block);

        // an equation is HTML by now, but only HTML that the author wrote has a parser
        var words = parent
            .Skip(place + 1)
            .TakeWhile(next => IsLeftOut(next)
                || next is not (HeadingBlock or FencedCodeBlock or HtmlBlock { Parser: not null }))
            .ToList();
        if (words.All(IsLeftOut))
        {
            Report(file, block, "there are no words to go beside this. Write them right below it");
            return;
        }

        // from the last to the first, so that the places before stay as they are
        parent.Insert(place + 1 + words.Count, MarkdownFile.Html("</div></div>"));
        parent.Insert(place + 1, MarkdownFile.Html("</div><div>"));
        parent.Insert(place, MarkdownFile.Html("<div class=\"beside\"><div>"));

        static bool IsLeftOut(Block next) => next is LinkReferenceDefinition
            || (next is FencedCodeBlock { Info: "fsharp" } code && MarkdownRules.IsHidden(code));
    }

    /// <summary>The same code in F#, if it is right below. RunExamples.cs checks that it shows the same.</summary>
    private static FencedCodeBlock? FSharpBelow(FencedCodeBlock block)
    {
        var place = block.Parent!.IndexOf(block);
        return block.Parent.ElementAtOrDefault(place + 1) is FencedCodeBlock { Info: "fsharp" } below
            && !MarkdownRules.IsHidden(below)
            ? below
            : null;
    }

    /// <summary>
    /// Takes out what fsharp hidden has, which only the check needs. Any other block that is left has no C# above it.
    /// </summary>
    private void CheckFSharp(MarkdownFile file)
    {
        var blocks = file.Document.Descendants<FencedCodeBlock>().Where(block => block.Info == "fsharp").ToList();
        foreach (var block in blocks)
        {
            if (MarkdownRules.IsHidden(block)) block.Parent!.Remove(block);
            else Report(file, block, "put this right below the csharp block that it goes with, which cannot be hidden");
        }
    }

    /// <summary>Turns links to Markdown files into addresses on the site.</summary>
    private void FollowLinks(MarkdownFile file, IReadOnlySet<MarkdownFile> published)
    {
        foreach (var link in file.Document.Descendants<LinkInline>())
        {
            var url = link.Url ?? "";
            if (IsOutside(url)) continue;

            var section = url.Split('#').ElementAtOrDefault(1);

            if (url == "")
                Report(file, link, "this link has no address");
            else if (content.Follow(file, url) is not { } target)
                Report(file, link, $"there is no page at {url}");
            else if (!published.Contains(target))
                Report(file, link, $"{target.Name} is a draft, because Index.md does not list it");
            else if (section is null)
                link.Url = target.Address;
            else if (!target.Ids.Contains(section))
                Report(file, link, $"{target.Name} has nothing called #{section}");
            else if (target != content.Home)
                link.Url = $"{target.Address}#{section}";
            else if (contents.Subjects.Any(subject => subject.Address == $"/{section}/"))
                link.Url = $"/{section}/";
            else
                Report(file, link, $"#{section} has no page, because Index.md lists no lesson under it");
        }
    }

    private static bool IsOutside(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address) && address.Scheme is "https" or "http" or "mailto";

    private void Report(MarkdownFile file, MarkdownObject place, string message) =>
        _mistakes.Add(new Mistake(file.Name, place.Line + 1, message));
}

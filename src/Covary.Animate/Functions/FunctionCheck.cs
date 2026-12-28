using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>
/// Finds out whether the functions of a script still say what they said while it ran. A film is drawn after the script
/// has gone on, so one that reads a variable, or a random number, would give another film without a word.
/// </summary>
/// <remarks>
/// Each time the script lets time pass is a step. Every function that is needed then is asked in the middle of it,
/// where nothing can change any more, and asked the same again before a picture. What was started may go on after the
/// last step, and that is one more, as long as the script changes nothing after the last Start. What goes wrong for
/// only a part of a step can still get by.
/// </remarks>
internal sealed class FunctionCheck(Clock clock, ShortMemory memory)
{
    private readonly List<IScriptFunction> _functions = [];
    private readonly List<Step> _steps = [];

    // what those that are new gave as they were added. With this, the variable of a loop is found before it is over
    private readonly List<(Answer Answer, int Jumps)> _first = [];

    private readonly Lock _lock = new();
    private int _checkedSteps;

    // the time that was still ahead at the last Start, and how many changes the script had made by then
    private (Step Step, int Changes)? _ahead;

    /// <summary>Asks a function from now on.</summary>
    public void Add(IScriptFunction function)
    {
        _functions.Add(function);

        // what is shown can change at this moment, and that would not be its fault
        var (answer, dependsOnShown) = clock.At(clock.Now, () => (Ask(function), clock.Run!.HasReadShown));
        if (!dependsOnShown) _first.Add((answer, clock.Jumps));
    }

    /// <summary>Asks all functions that a step needs, once the script has got to its end.</summary>
    public void EndStep(Moment start, Moment end)
    {
        CheckFirstAnswers(start);
        _first.Clear();
        _ahead = null;
        _steps.Add(AskAll(start, end));
    }

    /// <summary>
    /// Asks all functions for the time that is left until what has been started is over. If the script ends here, it
    /// never gets there.
    /// </summary>
    public void LookAhead(Moment start, Moment end) =>
        _ahead = end > start ? (AskAll(start, end), clock.Changes) : null;

    /// <summary>
    /// Throws if a function says something else than before. All steps are checked once, and the one with the picture
    /// each time, as a variable could change between two pictures.
    /// </summary>
    public void CheckBeforePicture(Moment time)
    {
        CheckFirstAnswers(clock.Reached);

        // the first picture checks, and those that are drawn beside it wait for that
        lock (_lock)
        {
            for (; _checkedSteps < _steps.Count; _checkedSteps++)
                Check(_steps[_checkedSteps].Middle, _steps[_checkedSteps].Answers);
        }

        if (_steps.FindLast(step => step.Start <= time) is { } current)
            Check(current.Middle, current.Answers);

        // with a change after that, another answer may be right
        if (_ahead is var (step, changes) && changes == clock.Changes) Check(step.Middle, step.Answers);
    }

    private Step AskAll(Moment start, Moment end)
    {
        var middle = new Moment(start.Microseconds + (end.Microseconds - start.Microseconds) / 2);
        var answers = clock.At(middle, () => memory.Answer<Answer[]>(
            () => [.. _functions.Where(function => function.IsNeededAt(middle)).Select(Ask)]));

        return new Step(start, middle, answers);
    }

    // something that the script has set at the same moment may have changed an answer, and rightly so
    private void CheckFirstAnswers(Moment time) => Check(
        time, _first.Where(first => first.Jumps == clock.Jumps).Select(first => first.Answer));

    private void Check(Moment time, IEnumerable<Answer> answers) => clock.At(time, () => memory.Answer(() =>
    {
        foreach (var answer in answers) Check(answer);

        return true;
    }));

    private void Check(Answer answer)
    {
        if (Ask(answer.Function) == answer) return;

        throw new InvalidOperationException(
            $"The {answer.Function.Description} gives something else at {clock.Now} than when it was asked before. It "
            + "reads a variable that has changed since, or a random number. Make that a Number, or copy it into a "
            + "variable that stays the same");
    }

    private static Answer Ask(IScriptFunction function) => new(function, function.FindFingerprint());

    private readonly record struct Answer(IScriptFunction Function, int Fingerprint);

    private sealed record Step(Moment Start, Moment Middle, Answer[] Answers);
}

namespace Covary.Animate.Timeline;

/// <summary>
/// What has been worked out for the question that is being answered: a whole picture, or one read of a property. With
/// it, groups that stand beside each other in a row are each placed once, and not again for every one after them.
/// </summary>
/// <remarks>
/// Everything is forgotten as soon as the question is answered, and each thread has its own. A script can only change
/// something between two questions, so it never gets an old answer. In a function that draws, only what is made there
/// can still change, and <see cref="Forget"/> is for that.
/// </remarks>
internal sealed class ShortMemory(Clock clock)
{
    private readonly ThreadLocal<Question?> _question = new();

    /// <summary>
    /// Answers a question, and remembers what it works out on the way. One that comes up inside another is a part of
    /// that.
    /// </summary>
    public T Answer<T>(Func<T> question)
    {
        if (_question.Value is not null) return question();

        _question.Value = new Question();
        try
        {
            return question();
        }
        finally
        {
            _question.Value = null;
        }
    }

    /// <summary>Works something out the first time it is asked at a moment, and remembers it after that.</summary>
    /// <param name="of">Whose value it is.</param>
    /// <param name="what">Which one of its values.</param>
    /// <param name="workOut">Gives the value.</param>
    public T Once<T>(object of, string what, Func<T> workOut) where T : notnull => Answer(() =>
    {
        var question = _question.Value!;
        var key = new Key(of, what, clock.Now);
        if (question.Notes.TryGetValue(key, out var known))
        {
            question.Used.UnionWith(known.Assumed);

            return (T)known.Value;
        }

        // this one may rest on fewer assumptions than whatever needs it
        var usedBefore = question.Used;
        question.Used = [];
        try
        {
            var value = workOut();
            question.Notes[key] = new Note(value, question.Used);
            question.InOrder.Add((key, clock.Run));
            if (question.Used.Count > 0) question.Assuming.Add(key);

            return value;
        }
        finally
        {
            usedBefore.UnionWith(question.Used);
            question.Used = usedBefore;
        }
    });

    /// <summary>
    /// Works something out while a thing is assumed to be somewhere else than it is, which it says itself when it sees
    /// <see cref="IsAssumed"/>. Whatever used that is forgotten afterwards.
    /// </summary>
    public T Assume<T>(object thing, Func<T> workOut) => Answer(() =>
    {
        var question = _question.Value!;
        question.Assumed.Add(thing, clock.Run?.Asking);
        try
        {
            return workOut();
        }
        finally
        {
            question.Assumed.Remove(thing);
            question.Used.Remove(thing);
            question.Assuming.RemoveAll(key => !question.Notes.TryGetValue(key, out var note)
                || (note.Assumed.Contains(thing) && question.Notes.Remove(key)));
        }
    });

    /// <summary>
    /// Whether this is asked inside of Assume for the thing. Throws in a function of the script that is asked there, as
    /// it would get the wrong place, and the right one depends on its answer.
    /// </summary>
    public bool IsAssumed(object thing)
    {
        if (_question.Value is not { } question || !question.Assumed.TryGetValue(thing, out var asking)) return false;
        if (clock.Run?.Asking is { } function && function != asking) throw Run.NeedsItself(function, between: []);
        NoteUse(thing);

        return true;
    }

    /// <summary>Notes that what is being worked out rests on the assumption about a thing, if there is one.</summary>
    public void NoteUse(object thing)
    {
        if (_question.Value is { } question && question.Assumed.ContainsKey(thing)) question.Used.Add(thing);
    }

    /// <summary>
    /// For something that was made in a function that draws, and changes there. Whatever has been worked out since that
    /// function began is forgotten. The rest cannot know of anything that was made in it.
    /// </summary>
    public void Forget()
    {
        if (_question.Value is not { } question) return;

        var latest = question.InOrder;
        while (latest.Count > 0 && Run.IsWithin(latest[^1].In, clock.Run))
        {
            question.Notes.Remove(latest[^1].Key);
            latest.RemoveAt(latest.Count - 1);
        }
    }

    private readonly record struct Key(object Of, string What, Moment Time);

    /// <summary>A value, and the things that it assumes to be somewhere else.</summary>
    private readonly record struct Note(object Value, HashSet<object> Assumed);

    private sealed class Question
    {
        public Dictionary<Key, Note> Notes { get; } = [];

        /// <summary>Every note with the run that it was made in, the latest last.</summary>
        public List<(Key Key, Run? In)> InOrder { get; } = [];

        /// <summary>Those that assume something, so that they are found without going through all.</summary>
        public List<Key> Assuming { get; } = [];

        /// <summary>What is assumed right now, and the function that was running when that began.</summary>
        public Dictionary<object, IScriptFunction?> Assumed { get; } = [];

        /// <summary>The part of that which the value being worked out has used so far.</summary>
        public HashSet<object> Used { get; set; } = [];
    }
}

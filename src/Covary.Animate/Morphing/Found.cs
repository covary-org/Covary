namespace Covary.Animate.Morphing;

/// <summary>
/// Remembers what was last found out about two things, because a change asks for the same two in each picture. Pictures
/// can be drawn side by side.
/// </summary>
/// <param name="find">Finds it out. It is always the same for the same two.</param>
internal sealed class Found<T, TResult>(Func<T, T, TResult> find) where T : class
{
    private Entry? _latest;

    public TResult Between(T from, T to)
    {
        var latest = _latest;
        if (latest is null || latest.From != from || latest.To != to)
            _latest = latest = new Entry(from, to, find(from, to));

        return latest.Result;
    }

    private sealed class Entry(T from, T to, TResult result)
    {
        public T From => from;

        public T To => to;

        public TResult Result => result;
    }
}

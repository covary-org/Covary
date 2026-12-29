namespace Covary.Animate.Morphing;

/// <summary>
/// Remembers what was last found out, because a change asks for the same in each picture. Pictures that are drawn side
/// by side can use it together. At worst, each of them then finds it out once.
/// </summary>
/// <param name="find">Finds it out. It always gives the same for the same key.</param>
internal sealed class LastResult<TKey, TResult>(Func<TKey, TResult> find) where TKey : struct
{
    private Entry? _latest;

    public TResult For(TKey key)
    {
        var latest = _latest;
        if (latest is null || !latest.Key.Equals(key)) _latest = latest = new Entry(key, find(key));

        return latest.Result;
    }

    // one object, so that no other thread gets a key with the result of another
    private sealed record Entry(TKey Key, TResult Result);
}

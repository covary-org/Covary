namespace Covary.Animate.Saving;

/// <summary>Does the slow part of a row of jobs side by side, and the rest one after the other.</summary>
internal static class InOrder
{
    /// <summary>
    /// Makes something from each item, several at once, and uses the results in the order of the items. If one fails,
    /// those before it have been used, and what it threw is thrown once the others have stopped.
    /// </summary>
    /// <param name="items">What to go through.</param>
    /// <param name="atOnce">
    /// How many are being made or wait to be used, at most. So a slow use holds up the making, and the memory is bounded.
    /// </param>
    /// <param name="make">Makes a result, on any thread.</param>
    /// <param name="use">Uses it, on the thread of the caller.</param>
    public static void ForEach<TItem, TResult>(
        IEnumerable<TItem> items,
        int atOnce,
        Func<TItem, TResult> make,
        Action<TResult> use)
    {
        var made = new Queue<Task<TResult>>();
        try
        {
            foreach (var item in items)
            {
                if (made.Count == atOnce) use(made.Dequeue().GetAwaiter().GetResult());
                made.Enqueue(Task.Run(() => make(item)));
            }

            while (made.Count > 0) use(made.Dequeue().GetAwaiter().GetResult());
        }
        finally
        {
            // only after a failure is anything left, and nobody needs to hear of a second one
            foreach (var task in made) ((IAsyncResult)task).AsyncWaitHandle.WaitOne();
        }
    }
}

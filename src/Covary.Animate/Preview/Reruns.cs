using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;

namespace Covary.Animate.Preview;

/// <summary>Runs a script again from the top each time its code has changed, one run after the other.</summary>
/// <param name="script">All of it. A run ends in StayUntilNextChange, as the script ends with Preview.</param>
internal sealed class Reruns(Action script)
{
    private readonly AutoResetEvent _hasChanged = new(initialState: false);

    /// <summary>Whether this is the second run or a later one.</summary>
    public bool HaveBegun { get; private set; }

    /// <summary>The code has changed. If that happens during a run, there is another one after it.</summary>
    public void NoteChange() => _hasChanged.Set();

    /// <summary>Waits for changes from the end of the first run on, and never comes back.</summary>
    /// <param name="onStart">Called before each run.</param>
    /// <param name="onFailure">Called with what a run has thrown, or with an error if it has not got to Preview.</param>
    [DoesNotReturn]
    [UnsupportedOSPlatform("browser")]
    public void RunAfterEachChange(Action onStart, Action<Exception> onFailure)
    {
        HaveBegun = true;
        while (true)
        {
            _hasChanged.WaitOne();
            onStart();
            try
            {
                script();
                onFailure(new InvalidOperationException("There was no call of Preview"));
            }
            catch (RunIsOver)
            {
            }
            catch (Exception mistake)
            {
                onFailure(mistake);
            }
        }
    }

    /// <summary>
    /// Stays until the next change, and then leaves the run by an exception. The first run never goes on after Preview,
    /// so no other one may do so either.
    /// </summary>
    [DoesNotReturn]
    [UnsupportedOSPlatform("browser")]
    public void StayUntilNextChange()
    {
        _hasChanged.WaitOne();
        _hasChanged.Set();

        throw new RunIsOver();
    }

    private sealed class RunIsOver : Exception;
}

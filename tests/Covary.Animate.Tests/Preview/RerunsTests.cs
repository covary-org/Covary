using System.Collections.Concurrent;
using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

public class RerunsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    // what happened, in this order. Taking the next one waits for it
    private readonly BlockingCollection<string> _events = [];

    [Fact]
    public void RunAfterEachChange_WhenRunsEndInDifferentWays_GoesOnWithTheNext()
    {
        Reruns? reruns = null;
        var run = 1;
        reruns = Begin(() =>
        {
            run++;
            if (run == 3) throw new InvalidOperationException("no");
            if (run == 4) return;
            Note($"film {run}");
            reruns!.StayUntilNextChange();
            Note("went on after Preview");
        });

        Assert.Equal("film 2", ChangeAndTake(reruns));
        Assert.Equal("no", ChangeAndTake(reruns));
        Assert.Equal("There was no call of Preview", ChangeAndTake(reruns));
        Assert.Equal("film 5", ChangeAndTake(reruns));
        Assert.Equal("film 6", ChangeAndTake(reruns));
        Assert.Empty(_events);
    }

    [Fact]
    public void NoteChange_DuringARun_LeadsToOneMoreRunAfterIt()
    {
        using var isGoing = new ManualResetEventSlim();
        Reruns? reruns = null;
        reruns = Begin(() =>
        {
            isGoing.Wait(Limit, TestContext.Current.CancellationToken);
            Note("film");
            reruns!.StayUntilNextChange();
        });

        Assert.Equal("start", Change(reruns));
        reruns.NoteChange();
        reruns.NoteChange();
        isGoing.Set();

        Assert.Equal(["film", "start", "film"], [Take(), Take(), Take()]);
        Assert.False(_events.TryTake(out _, 50, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ArgumentsFor_AScriptThatTakesSome_GivesThoseItWasStartedWith()
    {
        string[] commandLine = ["film.dll", "draft", "720"];

        var given = HotReload.ArgumentsFor(((Action<string[]>)WithArguments).Method, commandLine);
        Assert.Equal(["draft", "720"], Assert.IsType<string[]>(Assert.Single(given)));
        Assert.Empty(HotReload.ArgumentsFor(((Action)WithoutArguments).Method, commandLine));

        static void WithArguments(string[] args) { }
        static void WithoutArguments() { }
    }

    // it never comes back, so it has a thread that ends with the tests
    private Reruns Begin(Action script)
    {
        var reruns = new Reruns(script);
        Assert.False(reruns.HaveBegun);
        var thread = new Thread(() => reruns.RunAfterEachChange(
            onStart: () => Note("start"),
            onFailure: mistake => Note(mistake.Message)));
        thread.IsBackground = true;
        thread.Start();

        return reruns;
    }

    private string ChangeAndTake(Reruns reruns)
    {
        Assert.Equal("start", Change(reruns));
        Assert.True(reruns.HaveBegun);

        return Take();
    }

    private string Change(Reruns reruns)
    {
        reruns.NoteChange();

        return Take();
    }

    private void Note(string what) => _events.Add(what);

    private string Take() => _events.TryTake(out var next, Limit) ? next : "nothing";
}

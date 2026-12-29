using Covary.Animate.Saving;
using Covary.Animate.Timeline;

namespace Covary.Animate.Tests.Saving;

public class ClipTests
{
    private static readonly Moment End = Moment.FromSeconds(75.5);

    [Fact]
    public void CutAll_WhenThereAreMarks_GoesFromEachToTheNextAndToTheEnd()
    {
        var clips = Clip.CutAll([At(0, "one"), At(2.5, "two"), At(70, "three")], End);

        Assert.Equal(["one.mp4", "two.mp4", "three.mp4"], clips.Select(clip => clip.FileName));
        Assert.Equal([0, 2.5, 70], clips.Select(clip => clip.Mark.Time.Seconds));
        Assert.Equal([2.5, 70, 75.5], clips.Select(clip => clip.End.Seconds));
    }

    [Fact]
    public void WriteScript_WhenAClipHasNoNarration_HasOnlyItsTimes()
    {
        var clips = Clip.CutAll([At(0, "one", "What is it?"), At(2.5, "two"), At(65, "three", "That's it.")], End);

        Assert.Equal(
            """
            one.mp4, 0:00.00 to 0:02.50
            What is it?

            two.mp4, 0:02.50 to 1:05.00

            three.mp4, 1:05.00 to 1:15.50
            That's it.

            """.ReplaceLineEndings("\n"),
            Clip.WriteScript(clips));
    }

    [Fact]
    public void CutAll_WhenPartOfTheFilmWouldBeMissing_Throws()
    {
        Assert.Contains("no mark", Refusal());
        Assert.Contains("1.5 s before the first mark, late", Refusal(At(1.5, "late")));
    }

    [Fact]
    public void CutAll_WhenNoTimePassesAfterAMark_NamesIt()
    {
        Assert.Contains("mark one", Refusal(At(0, "one"), At(0, "two")));
        Assert.Contains("mark two", Refusal(At(0, "one"), At(75.5, "two")));
    }

    [Theory]
    [InlineData("in/out")]
    [InlineData("why?")]
    [InlineData("a\nb")]
    public void CutAll_WhenAFileCannotHaveTheName_Throws(string name) => Assert.Contains(name, Refusal(At(0, name)));

    [Theory]
    [InlineData("the push")]
    [InlineData("-y")]
    [InlineData("it's 100% \u03b1 'quoted'")]
    [InlineData("..")]
    public void CutAll_WhenANameIsOnlyUnusual_KeepsIt(string name) =>
        Assert.Equal($"{name}.mp4", Clip.CutAll([At(0, name)], End)[0].FileName);

    [Fact]
    public void CutAll_WhenTwoNamesDifferOnlyInCapitals_Throws() =>
        Assert.Contains("Push and push", Refusal(At(0, "Push"), At(1, "push")));

    private static string Refusal(params Mark[] marks) =>
        Assert.Throws<InvalidOperationException>(() => Clip.CutAll(marks, End)).Message;

    private static Mark At(double seconds, string name, string? narration = null) =>
        new(Moment.FromSeconds(seconds), name, narration);
}

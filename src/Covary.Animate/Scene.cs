using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Graphs;
using Covary.Animate.Preview;
using Covary.Animate.Saving;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// A film as it is being written. Each call adds to it at the time reached so far, and nothing is drawn yet. The middle
/// is (0, 0), and y goes up. Times are in seconds.
/// </summary>
public sealed class Scene : ICanvas
{
    private readonly Stage _stage;
    private readonly List<Mark> _marks = [];

    /// <summary>An empty scene, in Theme.Night if nobody says. Throws unless both sizes are above 0.</summary>
    public Scene(Theme? theme = null, double width = 16, double height = 9)
    {
        ValueChecks.CheckPositive(width, nameof(width));
        ValueChecks.CheckPositive(height, nameof(height));

        _stage = new Stage(theme ?? Theme.Night, width, height);
        Width = width;
        Height = height;
    }

    /// <summary>What the colours look like, and how thick lines are if nobody says.</summary>
    public Theme Theme => _stage.Theme;

    /// <summary>How many units fit across the picture.</summary>
    public double Width { get; }

    /// <summary>How many units fit from the bottom of the picture to the top.</summary>
    public double Height { get; }

    /// <summary>Which part of the scene is seen. At first that is all of it.</summary>
    public Camera Camera => _stage.Camera;

    /// <summary>How far the script has got or, inside a function that draws, the time of the picture.</summary>
    public double Time => _stage.Clock.Now.Seconds;

    /// <summary>
    /// What is on the scene now, from the back to the front. Members of groups are left out, as the group stands for
    /// them, and so is what goes away with a plane that is there itself.
    /// </summary>
    public IReadOnlyList<Drawable> Shown
    {
        get
        {
            _stage.Clock.Run?.NoteThatShownIsRead();

            return _stage.Expectations.Read(
                () => _stage.Cast.Shown, (before, after) => before.SequenceEqual(after), () => "what is on the scene");
        }
    }

    /// <summary>When the film ends. That is later than Time if something is still going on.</summary>
    internal Moment End { get; private set; }

    /// <summary>The moments with a name, from the first to the last.</summary>
    internal IReadOnlyList<Mark> Marks => _marks;

    Stage ICanvas.Stage => _stage;

    double ICanvas.Unit => 1;

    bool ICanvas.IsPinned => false;

    Mapping ICanvas.OnScene => Mapping.Identity;

    /// <summary>A number that can change during the film. Throws unless it is finite.</summary>
    public Number Number(double value) => new(_stage, value);

    /// <summary>
    /// Whatever the function gives, worked out again for each picture. It can be on the scene or on a plane, and what
    /// is made in the function lasts for that picture only. For several things, give a group.
    /// </summary>
    /// <remarks>
    /// The function may depend on Numbers, on Time and on other things in the film, and on nothing else that changes.
    /// It can read values, make things and set what it has made, but not change the scene. It is asked several times,
    /// also side by side.
    /// </remarks>
    public Live Live(Func<Drawable> draw) => Animate.Shapes.Live.Make(_stage, draw);

    /// <summary>
    /// A grid with a line at each whole number. Without limits it goes on past the picture, up to 100 units from
    /// (0, 0). The center is where the middle of it is on the scene, and the unit is how long 1 is there.
    /// </summary>
    public Plane Plane(
        (double Min, double Max)? x = null,
        (double Min, double Max)? y = null,
        SceneColor? color = null,
        Point center = default,
        double unit = 1) =>
        new(this, x, y, color ?? SceneColor.Faint, center, unit);

    /// <summary>
    /// Numbered axes. The center is where the middle of their four edges is on the scene, and the width and the height
    /// are in units of the scene. The numbers and the labels are outside of that, and need about 1 unit of room. What
    /// is on the axes is cut off at the edges. With names, those stand at x = 0, 1, 2 and so on in place of numbers,
    /// such as below bars.
    /// </summary>
    /// <remarks>
    /// Each axis goes through the 0 of the other, or lies at the edge that is nearest to it. Numbers in the middle of
    /// the axes are in front of the graphs. Words are never cut. Throws if a minimum is not below its maximum.
    /// </remarks>
    public Axes Axes(
        (double Min, double Max) x,
        (double Min, double Max) y,
        Point center = default,
        double width = 13,
        double height = 7,
        string? xLabel = null,
        string? yLabel = null,
        bool numbered = true,
        IReadOnlyList<string>? xNames = null) =>
        new(this, x, y, center, width, height, xLabel, yLabel, numbered, xNames);

    /// <summary>Shows things at once. Throws if one is there already.</summary>
    public void Add(params IEnumerable<Drawable> drawables)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Add));

        foreach (var drawable in CheckOwn(drawables)) _stage.Cast.Show([.. drawable.Contents.WithLabels]);
    }

    /// <summary>Takes things away at once, with everything in them or on them. Throws if one is not there.</summary>
    public void Remove(params IEnumerable<Drawable> drawables)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Remove));

        _stage.Cast.Remove(CheckOwn(drawables), _stage.Clock.Reached);
    }

    /// <summary>
    /// Plays animations side by side, and goes on when the longest is over. Each takes 1 second, unless Over says
    /// otherwise. Throws if one changes something that is not on the scene or is already changing, or if it has been
    /// played before.
    /// </summary>
    public void Play(params IEnumerable<Animation> animations)
    {
        var together = Animation.Together(animations);
        _stage.Animator.Play(together);

        WaitFor(together);
    }

    /// <summary>
    /// Starts an animation and goes on with the script at once. Gives it back for WaitFor. Throws where Play does.
    /// </summary>
    public Animation Start(Animation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);

        _stage.Animator.Play(animation);
        ExtendTo(EndOf(animation));
        _stage.Functions.LookAhead(_stage.Clock.Reached, End);

        return animation;
    }

    /// <summary>Lets time pass. What was started goes on, and the rest stands still.</summary>
    public void Wait(double seconds = 1)
    {
        ValueChecks.CheckNotNegative(seconds, nameof(seconds));

        AdvanceTo(Moment.FromSeconds(_stage.Clock.Reached.Seconds + seconds));
    }

    /// <summary>
    /// Waits until a started animation is over. If it already is, no time passes. Throws if it was never started.
    /// </summary>
    public void WaitFor(Animation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);

        AdvanceTo(EndOf(animation));
    }

    /// <summary>
    /// Gives this moment a name. The preview can jump here. The narration is the line to be spoken from here on, which
    /// is shown under the preview and never drawn. Throws if the name is empty, or if another mark has it.
    /// </summary>
    public void Mark(string name, string? narration = null)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Mark));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_marks.Find(mark => mark.Name == name) is { } other)
            throw new ArgumentException($"There is a mark {name} already, at {other.Time}", nameof(name));

        _marks.Add(new Mark(_stage.Clock.Reached, name, narration));
    }

    /// <summary>
    /// The picture at a time from 0 to the end, with a height in pixels. Throws if an animation was made and never
    /// played, or if a function gives something else than it gave while the script ran.
    /// </summary>
    /// <remarks>
    /// Each function is asked in the middle of every step of the script in which it is needed. One that goes wrong for
    /// only a part of a step is not found, and neither is one that goes wrong after the last Wait or Play, if anything
    /// is set or added after the last Start.
    /// </remarks>
    public Picture PictureAt(double time, int height = 1080) => PictureAt(time, height, isForVideo: false);

    /// <summary>
    /// What a function gives at a time of the film, from 0 to the end. For tests, and for measuring:
    /// <c>scene.At(1.5, () => dot.Center)</c>. Throws where PictureAt does, but an animation that has not been played
    /// only matters for a time after Time.
    /// </summary>
    public T At<T>(double time, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        var moment = Check(time);

        // a function that draws can look at another time too, and is being checked itself
        if (!_stage.Clock.IsDrawing)
        {
            // in Play(a.FadeIn(), b.MoveTo(scene.At(0, ...))) one is still waiting, but cannot change what has been
            if (moment > _stage.Clock.Reached) _stage.CheckAllIsUsed();
            _stage.CheckBeforeLooking(moment);
        }

        return _stage.Clock.At(moment, read);
    }

    /// <summary>
    /// Shows the film in a browser on this computer, with a time line, until the program is stopped. It is the last
    /// line of a script, as nothing after it is run. Throws where PictureAt does. Anybody who uses this computer can
    /// open the film meanwhile, and nobody else.
    /// </summary>
    /// <remarks>
    /// With <c>dotnet watch</c>, saving the script shows the new film at the same second, in the page that is open
    /// already. To do that the script is run again from the top in the same program.
    /// </remarks>
    [UnsupportedOSPlatform("browser")]
    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Preview()
    {
        CheckBeforePreview();

        var caller = new StackFrame(skipFrames: 1, needFileInfo: true);
        Screening.Show(this, caller.GetFileName());
    }

    /// <summary>
    /// Writes the film as .mp4, .webm, or .mov with nothing behind it, which needs the program ffmpeg. A path that ends
    /// in / gets a PNG file for each picture, and needs nothing. Replaces a film that is there already, and in a folder
    /// all files with names such as picture-00000.png.
    /// </summary>
    /// <param name="path">Where to. The folder of a video has to be there already.</param>
    /// <param name="height">In pixels. For a video it has to be even, and the width is rounded to be so too.</param>
    /// <param name="framesPerSecond">How many pictures there are for each second. The last one is the end.</param>
    /// <remarks>
    /// Throws where PictureAt does, and if no time passes. Throws an IOException if ffmpeg is missing or fails, or if
    /// a file cannot be written, and an UnauthorizedAccessException without the right to. Whatever was at the path then
    /// stays as it was. If you stop the program meanwhile, what is left over has "unfinished" in its name.
    /// </remarks>
    [UnsupportedOSPlatform("browser")]
    public void Save(string path, int height = 1080, int framesPerSecond = 60)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Save));
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        PrepareWriter(height, framesPerSecond).WriteAll(path);
    }

    /// <summary>
    /// Writes an .mp4 for each Mark, with its name, from there to the next one. Beside them, script.txt has the times
    /// and the narration. Makes the folder if it is not there. Needs ffmpeg and throws, as Save does.
    /// </summary>
    /// <param name="folder">Where to. Files with other names in it stay.</param>
    /// <param name="height">In pixels. It has to be even.</param>
    /// <param name="framesPerSecond">How many pictures there are for each second.</param>
    /// <remarks>
    /// Throws as well if the first mark is not at the start, if no time passes after a mark, or if a file cannot have
    /// the name of one. If ffmpeg fails, the clips before that are there already.
    /// </remarks>
    [UnsupportedOSPlatform("browser")]
    public void SaveClips(string folder, int height = 1080, int framesPerSecond = 60)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(SaveClips));
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        PrepareWriter(height, framesPerSecond).WriteClips(folder, Clip.CutAll(_marks, End));
    }

    Point ICanvas.FromScene(Point point) => point;

    Point ICanvas.MapBackArrow(Point arrow) => arrow;

    /// <summary>Finds what is wrong with the film while there is still somebody to tell.</summary>
    internal void CheckBeforePreview()
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Preview));

        PictureAt(0);
    }

    internal Picture PictureAt(double time, int height, bool isForVideo)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(PictureAt));
        var moment = Check(time);
        _stage.CheckAllIsUsed();
        _stage.CheckBeforeLooking(moment);

        return new Picture(_stage.Clock.At(moment, () => SceneDrawing.Draw(_stage)), this, height, isForVideo);
    }

    /// <summary>Finds what is wrong with the film before anything is written.</summary>
    [UnsupportedOSPlatform("browser")]
    private FilmWriter PrepareWriter(int height, int framesPerSecond)
    {
        ValueChecks.CheckPositive(height, nameof(height));
        ValueChecks.CheckPositive(framesPerSecond, nameof(framesPerSecond));
        PictureAt(0);
        if (End == default)
            throw new InvalidOperationException("The film takes no time. Use Play or Wait, or PictureAt for a picture");

        return new FilmWriter(this, height, framesPerSecond);
    }

    private Moment Check(double time)
    {
        ValueChecks.CheckNotNegative(time, nameof(time));
        if (time > Moment.Latest || Moment.FromSeconds(time) > End)
            throw new ArgumentOutOfRangeException(nameof(time), time, $"The film ends at {End}");

        return Moment.FromSeconds(time);
    }

    private void AdvanceTo(Moment time)
    {
        _stage.AdvanceTo(time);
        ExtendTo(time);
    }

    private void ExtendTo(Moment time)
    {
        if (time > End) End = time;
    }

    private static Moment EndOf(Animation animation) => animation.End ?? throw new InvalidOperationException(
        $"{animation.Name} was never started. Wait for what Start gives back, as Over, After and With make a new one");

    private Drawable[] CheckOwn(IEnumerable<Drawable> drawables)
    {
        ArgumentNullException.ThrowIfNull(drawables);
        Drawable[] all = [.. drawables];
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i] is null) throw new ArgumentException($"drawables[{i}] is null", nameof(drawables));
            if (all[i].Stage != _stage)
                throw new ArgumentException($"The {all[i].Description} belongs to another scene", nameof(drawables));
        }

        return all;
    }
}

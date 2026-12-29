using System.Reflection;
using Covary.Animate.Graphs;
using Covary.Animate.Shapes;
using Covary.Animate.Timeline;
using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Animate.Tests.Functions;

/// <summary>
/// What every public member does in a function that draws: it makes something, or reads a value, and otherwise it
/// throws and changes nothing.
/// </summary>
public class InAFunctionTests
{
    private readonly Scene _scene = new();
    private readonly Dot _dot;
    private readonly Text _label;
    private readonly Segment _segment;
    private readonly Arrow _arrow;
    private readonly Curve _curve;
    private readonly Circle _circle;
    private readonly Rectangle _rectangle;
    private readonly Polygon _polygon;
    private readonly Text _text;
    private readonly Part _part;
    private readonly Trail _trail;
    private readonly Plane _plane;
    private readonly Axes _axes;
    private readonly Graph _graph;
    private readonly FilledArea _area;
    private readonly Bars _bars;
    private readonly Live _live;
    private readonly Group _group;
    private readonly Number _number;
    private readonly Animation _made;
    private readonly Animation _started;
    private readonly Dot _hidden;
    private readonly Text _hiddenLabel;

    public InAFunctionTests()
    {
        _dot = _scene.Dot((1, 2));
        _label = _dot.Label("P");
        _segment = _scene.Segment((0, 0), (1, 1));
        _arrow = _scene.Arrow((1, 1));
        _curve = _scene.Curve([(0, 0), (1, 1)]);
        _circle = _scene.Circle((0, 0), 1);
        _rectangle = _scene.Rectangle((0, 0), 1, 1);
        _polygon = _scene.Polygon([(0, 0), (1, 1), (2, 0)]);
        _text = _scene.Text((0, 0), "a");
        _part = _scene.Text((0, 3), "some words")["words"];
        _trail = _scene.Trail(() => (0, 0));
        _plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        _axes = _scene.Axes(x: (-1, 1), y: (-1, 1));
        _graph = _axes.Function(x => x);
        _area = _axes.FillUnder(x => x);
        _bars = _axes.Bars([0], [1]);
        _live = _scene.Live(() => _scene.Dot((0, 0)));
        _group = _scene.Group(_circle, _rectangle);
        _number = _scene.Number(1);
        _hidden = _scene.Dot((0, 0));
        _hiddenLabel = _hidden.Label("hidden");
        _scene.Add(_dot, _segment, _arrow, _curve, _polygon, _text, _plane, _live, _group, _axes, _graph, _area, _bars);
        _started = _scene.Start(_dot.MoveBy((1, 0)));
        _made = _dot.FadeTo(0.5);
    }

    private IEnumerable<object> All =>
    [
        _scene, _scene.Camera, _number, _dot, _segment, _arrow, _curve, _circle, _rectangle, _polygon, _text, _plane,
        _live, _group, _part, _trail, _axes, _graph, _area, _bars, _bars.Members[0],
    ];

    /// <summary>One call for each method that makes something or reads a value.</summary>
    private (string Name, Func<object> Call)[] Allowed =>
    [
        ("Scene.At", () => _scene.At(0, () => _dot.Center)),
        ("Scene.Live", () => _scene.Live(() => _scene.Dot((0, 0)))),
        ("Scene.Number", () => _scene.Number(1)),
        ("Scene.Plane", () => _scene.Plane()),
        ("Number.ToString", () => _number.ToString()),
        ("Number.ToString", () => _number.ToString("F1", null)),
        ("Number.op_Implicit", () => 2 * _number),
        ("Scene.Axes", () => _scene.Axes((0, 1), (0, 1))),
        ("FlatCoordinates.ToScene", () => _plane.ToScene((1, 1))),
        ("FlatCoordinates.Function", () => _axes.Function(x => x)),
        ("FlatCoordinates.FillUnder", () => _axes.FillUnder(x => x)),
        ("FlatCoordinates.FillBetween", () => _plane.FillBetween(x => x, x => 1)),
        ("FlatCoordinates.Bars", () => _axes.Bars([0], [1])),
        ("FlatCoordinates.Scatter", () => _axes.Scatter([0], [1])),
        ("FlatCoordinates.Contours", () => _axes.Contours((x, y) => x, [0])),
        ("FlatCoordinates.VectorField", () => _axes.VectorField((x, y) => (x, y))),
        ("FlatCoordinates.SlopeField", () => _axes.SlopeField((x, y) => x)),
        ("Graph.At", () => _graph.At(0.5)),
        ("Curve.At", () => _curve.At(0.5)),
        ("Drawable.Label", () => _scene.Dot((0, 0)).Label("a")),
        ("Drawable.Label", () => _scene.Dot((0, 0)).Label(() => "a")),
        ("DrawableExtensions.Copy", () => _hidden.Copy()),
        ("DrawableExtensions.NextTo", () => _scene.Dot((0, 0)).NextTo(_dot, Side.Left)),
        ("DrawableExtensions.OnLayer", () => _scene.Dot((0, 0)).OnLayer(2)),
        ("CanvasExtensions.Dot", () => _plane.Dot((0, 0))),
        ("CanvasExtensions.Segment", () => _scene.Segment((0, 0), (1, 1))),
        ("CanvasExtensions.Segment", () => _scene.Segment(_dot, _text)),
        ("CanvasExtensions.Arrow", () => _scene.Arrow((1, 1))),
        ("CanvasExtensions.Arrow", () => _scene.Arrow((0, 0), (1, 1))),
        ("CanvasExtensions.Arrow", () => _scene.Arrow(_dot, _text)),
        ("CanvasExtensions.Circle", () => _scene.Circle((0, 0), 1)),
        ("CanvasExtensions.Rectangle", () => _scene.Rectangle((0, 0), 1, 1)),
        ("CanvasExtensions.Rectangle", () => _scene.Rectangle((0, 0), (1, 1))),
        ("CanvasExtensions.Rectangle", () => _scene.Rectangle(_dot)),
        ("CanvasExtensions.Polygon", () => _scene.Polygon([(0, 0), (1, 1), (2, 0)])),
        ("CanvasExtensions.Curve", () => _scene.Curve([(0, 0), (1, 1)])),
        ("CanvasExtensions.Curve", () => _scene.Curve(t => (t, t), 0, 1)),
        ("CanvasExtensions.Text", () => _scene.Text((0, 0), "a")),
        ("CanvasExtensions.Text", () => _scene.Text((0, 0), () => "a")),
        ("CanvasExtensions.Group", () => _scene.Group(_scene.Dot((0, 0)))),
        ("CanvasExtensions.Group", () => _scene.Group<Drawable>(_scene.Dot((0, 0)))),
        ("CanvasExtensions.Arc", () => _scene.Arc((0, 0), 1, 0, 1)),
        ("LayoutExtensions.Row", () => _scene.Row((1, 0), [_scene.Dot((0, 0)), _scene.Dot((0, 0))])),
        ("LayoutExtensions.Column", () => _scene.Column((1, 0), [_scene.Dot((0, 0)), _scene.Dot((0, 0))])),
        ("LayoutExtensions.Table", () => _scene.Table((1, 0), [[_scene.Dot((0, 0)), _scene.Dot((0, 0))]])),
    ];

    /// <summary>One call for each method that would change the scene.</summary>
    private (string Name, Action Call)[] Refused =>
    [
        ("Scene.Add", () => _scene.Add(_hidden)),
        ("Scene.Add", () => _scene.Add(_scene.Dot((0, 0)))),
        ("Scene.Remove", () => _scene.Remove(_dot)),
        ("Scene.Play", () => _scene.Play(_made)),
        ("Scene.Play", () => _scene.Play()),
        ("Scene.Start", () => _scene.Start(_made)),
        ("Scene.Wait", () => _scene.Wait()),
        ("Scene.Wait", () => _scene.Wait(0)),
        ("Scene.WaitFor", () => _scene.WaitFor(_started)),
        ("Scene.Mark", () => _scene.Mark("here")),
        ("Scene.PictureAt", () => _scene.PictureAt(0)),
        ("Scene.Preview", () => _scene.CheckBeforePreview()),
        ("Scene.Save", () => _scene.Save("film/")),
        ("Scene.SaveClips", () => _scene.SaveClips("clips")),
        ("Camera.Reset", () => _scene.Camera.Reset()),
        ("Camera.Bind", () => _scene.Camera.Bind(camera => camera.Width = 1)),
        ("Camera.Unbind", () => _scene.Camera.Unbind()),
        ("Camera.ZoomTo", () => _scene.Camera.ZoomTo((0, 0), 1)),
        ("Camera.ZoomTo", () => _scene.Camera.ZoomTo(_dot)),
        ("Number.To", () => _number.To(2)),
        ("Animation.Over", () => _made.Over(2)),
        ("Animation.After", () => _made.After(2)),
        ("Animation.With", () => _made.With(Easing.Linear)),
        ("Animation.Together", () => Animation.Together(_made)),
        ("Animation.InTurn", () => Animation.InTurn(_made)),
        ("Animation.Staggered", () => Animation.Staggered(1, _made)),
        ("Drawable.Draw", () => _hidden.Draw()),
        ("Drawable.FadeIn", () => _hidden.FadeIn()),
        ("Drawable.Grow", () => _hidden.Grow()),
        ("Drawable.FadeOut", () => _dot.FadeOut()),
        ("Drawable.Erase", () => _dot.Erase()),
        ("Drawable.FadeTo", () => _dot.FadeTo(0.5)),
        ("Drawable.MoveTo", () => _dot.MoveTo((0, 0))),
        ("Drawable.MoveBy", () => _dot.MoveBy((0, 0))),
        ("Drawable.MoveBy", () => _scene.Dot((0, 0)).MoveBy((0, 0))),
        ("Drawable.MoveAlong", () => _dot.MoveAlong(t => (t, 0))),
        ("Drawable.Rotate", () => _dot.Rotate(1)),
        ("Drawable.ScaleBy", () => _dot.ScaleBy(2)),
        ("Drawable.Pulse", () => _dot.Pulse()),
        ("Drawable.TurnInto", () => _dot.TurnInto(_hidden)),
        ("Drawable.Unbind", () => _dot.Unbind()),
        ("Drawable.Label", () => _dot.Label("a")),
        ("Drawable.Label", () => _dot.Label(() => "a")),
        ("Shape.Recolor", () => _dot.Recolor(SceneColor.Red)),
        ("FilledShape.Recolor", () => _polygon.Recolor(SceneColor.Red)),
        ("Segment.MoveTo", () => _segment.MoveTo((0, 0), (1, 1))),
        ("Arrow.MoveTo", () => _arrow.MoveTo((0, 0), (1, 1))),
        ("Curve.ChangeTo", () => _curve.ChangeTo([(0, 0), (1, 0)])),
        ("Polygon.ChangeTo", () => _polygon.ChangeTo([(0, 0), (1, 0), (0, 1)])),
        ("Text.ChangeTo", () => _text.ChangeTo("b")),
        ("Axes.ZoomTo", () => _axes.ZoomTo((0, 1), (0, 1))),
        ("Graph.ChangeTo", () => _graph.ChangeTo(x => 1)),
        ("FilledArea.ChangeTo", () => _area.ChangeTo(x => 1)),
        ("FilledArea.ChangeTo", () => _area.ChangeTo(x => 0, x => 1)),
        ("Bars.ChangeTo", () => _bars.ChangeTo([2])),
        ("Plane.Apply", () => _plane.Apply(Matrix<double>.Identity(2))),
        ("Plane.Apply", () => _plane.Apply((x, y) => (x, y))),
        ("Plane.Apply", () => _plane.Apply((Complex z) => z)),
        ("DrawableExtensions.Change", () => _dot.Change(dot => dot.Center = (0, 0))),
        ("DrawableExtensions.Bind", () => _dot.Bind(dot => dot.Radius = 1)),
        ("DrawableExtensions.Copy", () => _dot.Copy()),
        ("DrawableExtensions.Copy", () => _hiddenLabel.Copy()),
        ("DrawableExtensions.TurnInto", () => new[] { _dot }.TurnInto(_hidden)),
        ("DrawableExtensions.NextTo", () => _dot.NextTo(_text, Side.Left)),
        ("DrawableExtensions.OnLayer", () => _dot.OnLayer(2)),
        ("CanvasExtensions.Group", () => _scene.Group(_hidden)),
        ("CanvasExtensions.Group", () => _scene.Group(_scene.Dot((0, 0)), _hidden)),
        ("CanvasExtensions.Trail", () => _scene.Trail(_dot)),
        ("CanvasExtensions.Trail", () => _scene.Trail(() => _dot.Center)),
        ("LayoutExtensions.Row", () => _scene.Row((1, 0), [_hidden])),
        ("LayoutExtensions.Column", () => _scene.Column((1, 0), [_hidden])),
        ("LayoutExtensions.Table", () => _scene.Table((1, 0), [[_hidden]])),
    ];

    [Fact]
    public void Method_InAFunction_IsOnOneOfTheLists()
    {
        // plain values know no scene
        Type[] values =
            [typeof(Point), typeof(Box), typeof(SceneColor), typeof(Theme), typeof(Easing), typeof(Picture)];
        const BindingFlags Declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var expected = typeof(Scene).Assembly.GetExportedTypes()
            .Except(values)
            .Where(type => !type.IsEnum && !type.IsNested && !type.IsInterface)
            .SelectMany(type => type
                .GetMethods(Declared)
                .Where(method => !method.Name.StartsWith("get_") && !method.Name.StartsWith("set_"))
                .Where(method => method.GetCustomAttribute<ObsoleteAttribute>() is null) // it does not compile
                .Select(method => $"{type.Name}.{method.Name}"))
            .Distinct();

        var listed = Allowed.Select(it => it.Name).Concat(Refused.Select(it => it.Name)).Distinct();

        Assert.Equal(expected.Order(), listed.Order());
    }

    [Fact]
    public void Method_ThatMakesOrReads_Works()
    {
        var before = At(0.5, () => _scene.Everyone());
        foreach (var (_, call) in Allowed) Assert.NotNull(At(0.5, call));

        Assert.Equal(before, At(0.5, () => _scene.Everyone()));
        Assert.Same(_label, Assert.Single(_dot.Surroundings.Labels));
    }

    [Fact]
    public void Method_ThatWouldChangeTheScene_Throws()
    {
        var time = _scene.Time;
        foreach (var (name, call) in Refused)
        {
            var error = Assert.Throws<InvalidOperationException>(() => Run(call));
            Assert.True(error.Message.Contains("not possible here"), $"{name}: {error.Message}");
        }

        // in a Live, an easing and a function for a plane it is the same
        Assert.Throws<InvalidOperationException>(
            () => _scene.Live(() => { _scene.Wait(); return _scene.Dot((0, 0)); }));
        Assert.Throws<InvalidOperationException>(() => _made.With(t => { _scene.Wait(); return t; }));
        var apply = _plane.Apply((x, y) => { _scene.Wait(); return (x, y); });
        Assert.Throws<InvalidOperationException>(() => _scene.Play(apply));
        var isLate = false;
        var move = _text.MoveBy((1, 0)).With(t => { if (isLate) _scene.Wait(); return t; });
        isLate = true;
        Assert.Throws<InvalidOperationException>(() => _scene.Play(move));

        Assert.Equal(time, _scene.Time);
        Assert.Same(_hiddenLabel, Assert.Single(_hidden.Surroundings.Labels));
        Assert.Null(_hidden.Surroundings.Container);
        Assert.False(_hidden.Presence.Now.IsThere);
    }

    [Fact]
    public void Property_OfWhatIsThere_CanBeReadInAFunctionAndNotSet()
    {
        var count = 0;
        foreach (var thing in All)
        {
            foreach (var property in thing.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;

                // Value of a Number, Center of a drawable, and so on
                var value = At(0.5, () => property.GetValue(thing));
                if (property.SetMethod is null) continue;

                var error = Assert.Throws<TargetInvocationException>(() => Run(() => property.SetValue(thing, value)));
                Assert.IsType<InvalidOperationException>(error.InnerException);
                Assert.Contains("not possible here", error.InnerException.Message);
                count++;
            }
        }

        // the six of every drawable, for eleven of them, and those that only some have
        Assert.True(count > 6 * 11, $"{count}");
    }

    [Fact]
    public void Property_OfWhatIsMadeInAFunction_CanBeSetThere()
    {
        // the same kinds as those above, and other values than they begin with
        Dictionary<string, object> others = new()
        {
            ["Opacity"] = 0.5,
            ["Center"] = new Point(3, 4),
            ["Angle"] = 1.0,
            ["Scale"] = 2.0,
            ["Layer"] = 5,
            ["Pinned"] = true,
            ["Color"] = SceneColor.Red,
            ["Fill"] = SceneColor.Red,
            ["Outline"] = SceneColor.Blue,
            ["LineWidth"] = 9.0,
            ["Radius"] = 7.0,
            ["Width"] = 7.0,
            ["Height"] = 7.0,
            ["Size"] = 7.0,
            ["From"] = new Point(8, 9),
            ["To"] = new Point(8, 9),
            ["Value"] = 7.0,
        };
        Func<object>[] makers =
        [
            () => _scene.Number(1), () => _scene.Dot((1, 2)), () => _plane.Dot((1, 2)),
            () => _scene.Segment((0, 0), (1, 1)), () => _scene.Arrow((1, 1)), () => _scene.Curve([(0, 0), (1, 1)]),
            () => _scene.Circle((0, 0), 1), () => _scene.Rectangle((0, 0), 1, 1),
            () => _scene.Polygon([(0, 0), (1, 1), (2, 0)]), () => _scene.Text((0, 0), "a"), () => _scene.Plane(),
            () => _scene.Live(() => _scene.Dot((0, 0))), () => _scene.Group(_scene.Dot((0, 0))),
            () => _scene.Text((0, 0), "some words")["some"],
        ];

        foreach (var make in makers)
        {
            var settable = make().GetType().GetProperties().Where(property => property.SetMethod is not null);
            foreach (var property in settable)
            {
                var (before, after) = At(0.5, () =>
                {
                    var made = make();
                    var first = property.GetValue(made);
                    property.SetValue(made, others[property.Name]);

                    return (first, property.GetValue(made));
                });

                Assert.NotEqual(others[property.Name], before);
                if (after is Point place) Near.Equal((Point)others[property.Name], place);
                else Assert.Equal(others[property.Name], after);
            }
        }
    }

    [Fact]
    public void Property_OfWhatAnotherFunctionMade_CannotBeSet()
    {
        Dot? made = null;
        _scene.Live(() => made = _scene.Dot((7, 0)));

        // that one is over, and here the outer one is still running
        Assert.Throws<InvalidOperationException>(() => Run(() => made!.Radius = 1));
        Assert.Throws<InvalidOperationException>(() => _scene.Live(() =>
        {
            var outer = _scene.Dot((0, 0));
            var inner = _scene.Live(() => { outer.Radius = 1; return _scene.Dot((1, 1)); });

            return _scene.Group(outer, inner);
        }));
    }

    [Fact]
    public void Add_ForWhatWasMadeInAFunction_SaysThatItIsGone()
    {
        Drawable? made = null;
        _scene.Live(() => made = _scene.Dot((7, 0)));

        Assert.Contains(
            "Dot at (7, 0) was made in a function that draws, and is gone after that",
            Assert.Throws<InvalidOperationException>(() => _scene.Add(made!)).Message);

        // nor in another function, or another run of the same one
        Assert.Throws<InvalidOperationException>(() => At(0, () => _scene.Group(made!)));
        Assert.Throws<InvalidOperationException>(() => At(0, () => made!.NextTo(_dot, Side.Left)));
        Assert.Throws<InvalidOperationException>(() => At(0, () => made!.Label("a")));
    }

    private void Run(Action call) => At(0.5, () =>
    {
        call();

        return true;
    });

    /// <summary>What Scene.At does, which would not do it as long as one animation is not played.</summary>
    private T At<T>(double time, Func<T> read) =>
        ((ICanvas)_scene).Stage.Clock.At(Moment.FromSeconds(time), read);
}

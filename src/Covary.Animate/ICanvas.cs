using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Graphs;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;

namespace Covary.Animate;

/// <summary>
/// Somewhere with coordinates that things can be put on: a <see cref="Scene"/>, <see cref="Axes"/> or a
/// <see cref="Plane"/>. The methods in <see cref="CanvasExtensions"/> make them. Only Covary can make a new kind of
/// canvas.
/// </summary>
public interface ICanvas
{
    internal Stage Stage { get; }

    /// <summary>How many units of the scene one of its own is, before anything has happened to it.</summary>
    internal double Unit { get; }

    /// <summary>Whether it keeps its place on the picture when the camera moves.</summary>
    internal bool IsPinned { get; }

    /// <summary>Takes its coordinates to the scene, as it is now.</summary>
    internal Mapping OnScene { get; }

    /// <summary>Where whatever is on it is cut off now, or null if it goes on past its edges.</summary>
    internal Edges? Edges => null;

    /// <summary>The point of the canvas that one sees at a point of the scene. Throws if there is not one.</summary>
    internal Point FromScene(Point point);

    /// <summary>
    /// For the arrow between two points of something that keeps its shape, such as a word: the arrow between the points
    /// of the canvas where one sees those two. They differ if a matrix has been applied. Throws if there is not one.
    /// </summary>
    internal Point MapBackArrow(Point arrow);
}

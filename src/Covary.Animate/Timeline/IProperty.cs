namespace Covary.Animate.Timeline;

/// <summary>A property of any type, for those who only want to hand on what a function has set.</summary>
internal interface IProperty
{
    /// <summary>Changes to the value that a draft has for it, or not at all if there is none.</summary>
    void ChangeTo(Draft draft, Timing timing);
}

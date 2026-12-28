namespace Covary.Animate.Timeline;

/// <summary>
/// A function that the script has given away, and that is asked again for each picture. It may only read and make
/// things, and cannot need its own answer.
/// </summary>
internal interface IScriptFunction
{
    /// <summary>For messages. It is known without asking the function.</summary>
    string Description { get; }
}

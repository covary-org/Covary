using Covary.Animate.Timeline;

namespace Covary.Animate.Functions;

/// <summary>
/// A function that the script has given away, and that is asked again for each picture. It may only read and make
/// things, and cannot need its own answer.
/// </summary>
internal interface IScriptFunction
{
    /// <summary>For messages. It is known without asking the function.</summary>
    string Description { get; }

    /// <summary>Whether a picture at a time depends on it.</summary>
    bool IsNeededAt(Moment time);

    /// <summary>
    /// Asks it now, and gives a number that stands for the answer. It is the same for two answers that look the same.
    /// </summary>
    int FindFingerprint();
}

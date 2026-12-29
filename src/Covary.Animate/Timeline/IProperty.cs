namespace Covary.Animate.Timeline;

/// <summary>A property of any type, for those who only hand on what a function has set.</summary>
internal interface IProperty
{
    /// <summary>For messages, such as Dot.Center.</summary>
    string Name { get; }

    /// <summary>Changes to the value that a draft has for it, or not at all if there is none.</summary>
    void ChangeTo(Draft draft, Timing timing);

    /// <summary>Lets a function say from now on what it is, if that is one of those that it sets.</summary>
    void Bind(Binding binding);

    /// <summary>Ends that. It stays at the last value, which a draft has.</summary>
    void Unbind(Binding binding, Draft last);
}

namespace Covary.Animate.Timeline;

/// <summary>A property whose new value can be collected first, and turned into a change afterwards.</summary>
internal interface IDraftable
{
    /// <summary>From here on, setting the property only notes the value, and reading it gives that value.</summary>
    void StartDraft();

    /// <summary>Goes back to normal, and gives the change to the noted value, or null if nothing was set.</summary>
    Action<Timing>? EndDraft();
}

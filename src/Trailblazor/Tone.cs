namespace Trailblazor;

/// <summary>The meaning a component's color conveys.</summary>
public enum Tone
{
    /// <summary>The app's main action color.</summary>
    Primary,

    /// <summary>A second accent, for actions beside the main one.</summary>
    Secondary,

    /// <summary>Gray, with no meaning of its own, such as for Cancel.</summary>
    Neutral,

    /// <summary>Something worked or is in good order.</summary>
    Success,

    /// <summary>Something needs care before going on.</summary>
    Warning,

    /// <summary>An error, or an action that destroys something or can't be undone.</summary>
    Danger,

    /// <summary>Information with no urgency.</summary>
    Info,
}

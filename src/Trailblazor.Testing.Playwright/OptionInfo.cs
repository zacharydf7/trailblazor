namespace Trailblazor.Testing.Playwright;

/// <summary>An option of a select, list box or tree select, and its state.</summary>
/// <param name="Text">The option's name, as a screen reader hears it, or a tree select item's text.</param>
/// <param name="Disabled">Whether the option is turned off, so it can't be chosen.</param>
/// <param name="Chosen">Whether the option is chosen.</param>
public sealed record OptionInfo(string Text, bool Disabled, bool Chosen)
{
    /// <summary>The name of the group the option is in, as a screen reader hears it, or null when it's in none.
    /// </summary>
    public string? Group { get; init; }

    /// <summary>Why the option is off, as it shows under the option, or null when it's on or gives no reason.</summary>
    public string? DisabledReason { get; init; }
}

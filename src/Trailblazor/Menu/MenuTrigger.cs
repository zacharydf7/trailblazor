namespace Trailblazor;

/// <summary>What a custom <see cref="TbMenu"/> trigger needs.</summary>
public sealed record MenuTrigger
{
    /// <summary>The attributes for the button that opens the menu: its id (the id given to the
    /// <see cref="TbMenu"/>, if any), ARIA state, and popovertarget, or <c>disabled</c> when the menu is disabled. With
    /// <see cref="TbMenu.AttachOnFirstUse"/>, handlers for the first use take popovertarget's place until then, so
    /// give the button no click handler of its own, which would replace theirs.
    /// Put them on it as <c>@attributes="context.Attributes"</c>.</summary>
    public required IReadOnlyDictionary<string, object> Attributes { get; init; }
}

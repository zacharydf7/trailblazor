namespace Trailblazor.Testing.Playwright;

/// <summary>One action of a row in a <c>TbActionColumn</c>.</summary>
/// <param name="Label">The text the action shows in the row, which is its <c>LoadingLabel</c>, when it has one,
/// while it loads.</param>
/// <param name="Disabled">Whether the action is off for the row.</param>
/// <param name="Loading">Whether the action is loading for the row, so it ignores clicks.</param>
public sealed record RowActionInfo(string Label, bool Disabled, bool Loading)
{
    /// <summary>The action's <c>DisabledReason</c> for the row, or null when it's on or gives no reason.</summary>
    public string? DisabledReason { get; init; }
}

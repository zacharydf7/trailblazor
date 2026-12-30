namespace Trailblazor;

/// <summary>The words <see cref="TbModelFields{TModel}"/> shows for a <c>bool?</c>'s choices and a collection's count.
/// Each one left null uses the app's text.</summary>
public sealed record ModelFieldsLabels
{
    /// <summary>The choice for true in the list of a <c>bool?</c> property. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterYes"/>.</summary>
    public string? Yes { get; init; }

    /// <summary>The choice for false in the list of a <c>bool?</c> property. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterNo"/>.</summary>
    public string? No { get; init; }

    /// <summary>What a collection shows in place of its items, with <c>{0}</c> for how many it holds. Leave it null
    /// for the app's text for <see cref="TbStrings.PropertyGridItemCount"/>.</summary>
    public string? ItemCount { get; init; }
}

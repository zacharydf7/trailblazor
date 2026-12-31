namespace Trailblazor;

/// <summary>The words a property grid shows and says to screen readers.</summary>
public sealed record PropertyGridLabels
{
    /// <summary>Names the search box that <see cref="TbPropertyGrid{TModel}.Searchable"/> adds, and shows in it while
    /// it's empty. Leave it null for the app's text for <see cref="TbStrings.PropertyGridSearch"/>.</summary>
    public string? Search { get; init; }

    /// <summary>Shown and read out when no property's label contains the search's text. Leave it null for the app's
    /// text for <see cref="TbStrings.SelectNoResults"/>.</summary>
    public string? NoResults { get; init; }

    /// <summary>Read out with the number of properties whose labels contain the search's text, with <c>{0}</c> for the
    /// number. Leave it null for the app's text for <see cref="TbStrings.SelectResults"/>.</summary>
    public string? Results { get; init; }

    /// <summary>The choice for true in the list of a <c>bool?</c> property. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterYes"/>.</summary>
    public string? Yes { get; init; }

    /// <summary>The choice for false in the list of a <c>bool?</c> property. Leave it null for the app's text for
    /// <see cref="TbStrings.DataGridFilterNo"/>.</summary>
    public string? No { get; init; }

    /// <summary>What a collection shows in place of its items, with <c>{0}</c> for how many it holds. Leave it null
    /// for the app's text for <see cref="TbStrings.PropertyGridItemCount"/>.</summary>
    public string? ItemCount { get; init; }

    /// <summary>Shown when an <c>AsyncValidationAttribute</c> throws while checking a new value, as when its server
    /// can't be reached, with <c>{0}</c> for the property's label. Leave it null for the app's text for
    /// <see cref="TbStrings.FieldCheckFailed"/>.</summary>
    public string? CheckFailed { get; init; }
}

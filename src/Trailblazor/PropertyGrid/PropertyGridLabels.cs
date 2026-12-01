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
}

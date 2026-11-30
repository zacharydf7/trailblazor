namespace Trailblazor;

/// <summary>The words a select shows and says to screen readers.</summary>
public sealed record SelectLabels
{
    /// <summary>Names the box above the list and shows in it while it's empty. Leave it null for the app's text for
    /// <see cref="TbStrings.SelectFilter"/>.</summary>
    public string? Filter { get; init; }

    /// <summary>Shown and read out when no option contains the filter's text, or a multiple select's <c>Search</c>
    /// finds nothing. Leave it null for the app's text for <see cref="TbStrings.SelectNoResults"/>.</summary>
    public string? NoResults { get; init; }

    /// <summary>Read out with the number of options that contain the filter's text, or that a multiple select's
    /// <c>Search</c> found, with <c>{0}</c> for the number. Leave it null for the app's text for
    /// <see cref="TbStrings.SelectResults"/>.</summary>
    public string? Results { get; init; }

    /// <summary>Shown in a multiple select's list while its <c>Search</c> runs, and read out when one is still running
    /// after half a second. Leave it null for the app's text for <see cref="TbStrings.AutocompleteSearching"/>.
    /// </summary>
    public string? Searching { get; init; }

    /// <summary>Shown in a multiple select's list, and read out, when its <c>Search</c> fails. Leave it null for the
    /// app's text for <see cref="TbStrings.AutocompleteSearchFailed"/>.</summary>
    public string? SearchFailed { get; init; }

    /// <summary>Shown in a multiple select's list until the user has typed the <c>MinCharacters</c> its <c>Search</c>
    /// needs. Leave it null for the app's text for <see cref="TbStrings.AutocompleteTypeToSearch"/>.</summary>
    public string? TypeToSearch { get; init; }

    /// <summary>Names a multiple select's option that adds the typed text as a new value through <c>NewItem</c>, with
    /// <c>{0}</c> for the text. Leave it null for the app's text for <see cref="TbStrings.MultiSelectAdd"/>.</summary>
    public string? Add { get; init; }

    /// <summary>Read out when that option adds a value, with <c>{0}</c> for the value's text. Leave it null for the
    /// app's text for <see cref="TbStrings.MultiSelectAdded"/>.</summary>
    public string? Added { get; init; }

    /// <summary>Shown and read out in the list when it has no options, such as "You haven't saved a route yet". Leave
    /// it null for the app's text for <see cref="TbStrings.SelectEmpty"/>.</summary>
    public string? Empty { get; init; }

    /// <summary>Names the clear button. Leave it null for the app's text for <see cref="TbStrings.SelectClear"/>.
    /// </summary>
    public string? Clear { get; init; }

    /// <summary>Read out when a chip is removed from a multiple select, with <c>{0}</c> for its option. Leave it null
    /// for the app's text for <see cref="TbStrings.MultiSelectRemoved"/>.</summary>
    public string? Removed { get; init; }

    /// <summary>Names the option that chooses every option of a multiple select. Leave it null for the app's text for
    /// <see cref="TbStrings.MultiSelectSelectAll"/>.</summary>
    public string? SelectAll { get; init; }

    /// <summary>Read out when a multiple select reaches its <c>MaxSelected</c>, with <c>{0}</c> for the limit. Leave it
    /// null for the app's text for <see cref="TbStrings.MultiSelectLimitReached"/>.</summary>
    public string? LimitReached { get; init; }

    /// <summary>Ends a multiple select's field when <c>MaxShown</c> leaves chosen options out, with <c>{0}</c> for how
    /// many. Leave it null for the app's text for <see cref="TbStrings.MultiSelectMore"/>.</summary>
    public string? More { get; init; }
}

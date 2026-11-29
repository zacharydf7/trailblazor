namespace Trailblazor;

/// <summary>The words a select shows and says to screen readers.</summary>
public sealed record SelectLabels
{
    /// <summary>Names the filter box and shows in it while it's empty. Leave it null for the app's text for <see
    /// cref="TbStrings.SelectFilter"/>.</summary>
    public string? Filter { get; init; }

    /// <summary>Shown and read out when no option contains the filter's text. Leave it null for the app's text for
    /// <see cref="TbStrings.SelectNoResults"/>.</summary>
    public string? NoResults { get; init; }

    /// <summary>Read out with the number of options that contain the filter's text, with <c>{0}</c> for the number.
    /// Leave it null for the app's text for <see cref="TbStrings.SelectResults"/>.</summary>
    public string? Results { get; init; }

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

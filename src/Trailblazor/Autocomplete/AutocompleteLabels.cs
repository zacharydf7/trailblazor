namespace Trailblazor;

/// <summary>The words a <see cref="TbAutocomplete{TValue}"/> shows and says to screen readers.</summary>
public sealed record AutocompleteLabels
{
    /// <summary>Names the clear button. Leave it null for the app's text for <see
    /// cref="TbStrings.AutocompleteClear"/>.</summary>
    public string? Clear { get; init; }

    /// <summary>Shown in the list while a search runs, and said politely when one is still running after half a second.
    /// Leave it null for the app's text for <see cref="TbStrings.AutocompleteSearching"/>.</summary>
    public string? Searching { get; init; }

    /// <summary>Shown in the list when nothing matches. Leave it null for the app's text for <see
    /// cref="TbStrings.AutocompleteNoResults"/>.</summary>
    public string? NoResults { get; init; }

    /// <summary>Shown in the list, and read out, when the search fails. Leave it null for the app's text for <see
    /// cref="TbStrings.AutocompleteSearchFailed"/>.</summary>
    public string? SearchFailed { get; init; }

    /// <summary>Shown in the list before the user has typed enough to search. Leave it null for the app's text for
    /// <see cref="TbStrings.AutocompleteTypeToSearch"/>.</summary>
    public string? TypeToSearch { get; init; }

    /// <summary>Read out when the number of suggestions changes, with <c>{0}</c> for the number. Leave it null for the
    /// app's text for <see cref="TbStrings.AutocompleteResults"/>.</summary>
    public string? Results { get; init; }

    /// <summary>With <c>FreeText</c>, names the option that takes the typed text, with <c>{0}</c> for the text. Leave
    /// it null for the app's text for <see cref="TbStrings.AutocompleteUse"/>.</summary>
    public string? Use { get; init; }

    /// <summary>The message for a value longer than <c>MaxLength</c>, with <c>{0}</c> for the field's label and
    /// <c>{1}</c> for the limit. Leave it null for the app's text for <see cref="TbStrings.TextFieldTooLong"/>.
    /// </summary>
    public string? TooLong { get; init; }

    /// <summary>What screen readers hear for the counter without a limit, with <c>{0}</c> for the count. Leave it null
    /// for the app's text for <see cref="TbStrings.TextFieldCount"/>.</summary>
    public string? Count { get; init; }

    /// <summary>What screen readers hear for the counter with a limit, with <c>{0}</c> for the count and <c>{1}</c> for
    /// the limit. Leave it null for the app's text for <see cref="TbStrings.TextFieldCountOfLimit"/>.</summary>
    public string? CountOfLimit { get; init; }

    /// <summary>What's announced as the text nears the limit, with <c>{0}</c> for the characters left. Leave it null
    /// for the app's text for <see cref="TbStrings.TextFieldCharactersLeft"/>.</summary>
    public string? CharactersLeft { get; init; }
}

namespace Trailblazor;

/// <summary>The words a mention input shows and says to screen readers. Each one left null uses the app's text.</summary>
public sealed record MentionInputLabels
{
    /// <summary>Read out as suggestions come in, with <c>{0}</c> for how many. Leave it null for the app's text for
    /// <see cref="TbStrings.MentionInputSuggestions"/>.</summary>
    public string? Suggestions { get; init; }

    /// <summary>Shown in the list, and read out, when a search is still running after half a second. Leave it null for
    /// the app's text for <see cref="TbStrings.AutocompleteSearching"/>.</summary>
    public string? Searching { get; init; }

    /// <summary>Shown in the list, and read out, when the search fails. Leave it null for the app's text for
    /// <see cref="TbStrings.MentionInputSearchFailed"/>.</summary>
    public string? SearchFailed { get; init; }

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

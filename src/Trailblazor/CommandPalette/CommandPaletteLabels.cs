namespace Trailblazor;

/// <summary>The words a <see cref="TbCommandPalette{TItem}"/> shows and says to screen readers, other than its name and
/// placeholder.</summary>
public sealed record CommandPaletteLabels
{
    /// <summary>Shown in the list, and read out, when nothing matches. Leave it null for the app's text for <see
    /// cref="TbStrings.CommandPaletteNoResults"/>.</summary>
    public string? NoResults { get; init; }

    /// <summary>Read out when the number of results changes, with <c>{0}</c> for the number. Leave it null for the
    /// app's text for <see cref="TbStrings.CommandPaletteResults"/>.</summary>
    public string? Results { get; init; }

    /// <summary>Shown under the matching commands while a <c>Search</c> runs, and said politely when one is still
    /// running after half a second. Leave it null for the app's text for <see
    /// cref="TbStrings.AutocompleteSearching"/>.</summary>
    public string? Searching { get; init; }

    /// <summary>Shown under the matching commands, and read out, when a <c>Search</c> fails. Leave it null for the
    /// app's text for <see cref="TbStrings.CommandPaletteSearchFailed"/>.</summary>
    public string? SearchFailed { get; init; }

    /// <summary>Describes the shortcut in a <see cref="TbHotkeysHelp"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.CommandPaletteShortcut"/>.</summary>
    public string? Shortcut { get; init; }
}

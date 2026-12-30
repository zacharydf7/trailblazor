using AngleSharp.Dom;

namespace Trailblazor.Testing;

internal static class ChipParts
{
    internal static string TextOf(IElement chip) => Choices.NameOf(chip.QuerySelector("[data-part=label]")!);

    // A tag input's tags and a multi-select's chosen options share the chip's class, but not its parts.
    internal static IEnumerable<IElement> Only(IEnumerable<IElement> chips) =>
        chips.Where(chip => chip.QuerySelector(":scope > [data-part=action]") is not null);

    internal static IElement Find(IReadOnlyList<IElement> chips, string text)
    {
        var found = Only(chips).Where(chip => TextOf(chip) == text).ToList();
        return found.Count == 1 ? found[0] : throw new InvalidOperationException(found.Count == 0
            ? $"No chip shows \"{text}\"." : $"{found.Count} chips show \"{text}\".");
    }

    internal static bool IsDisabled(IElement chip) => chip.ClassList.Contains("tb-chip--disabled");

    internal static IElement Unlocked(IElement chip)
    {
        if (IsDisabled(chip))
        {
            throw new InvalidOperationException("This chip is disabled, so a user can't click it.");
        }

        return chip.HasAttribute("data-static") ? throw new InvalidOperationException("On a static page a chip's "
            + "buttons do nothing; render the page interactively to use them.") : chip;
    }
}

using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbAccordionItem</c>, found by its header's text or an element.</summary>
public sealed class TbAccordionItemDriver
{
    private readonly Func<IElement> _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;

    internal TbAccordionItemDriver(string header, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (() => Find(header, findAll), findAll);

    internal TbAccordionItemDriver(Func<IElement> item, Func<string, IReadOnlyList<IElement>> findAll) =>
        (_trigger, _findAll) = (() => TriggerOf(item()), findAll);

    /// <summary>The item, around its header and panel.</summary>
    public IElement Element => Trigger.Closest(".tb-accordion__item")!;

    /// <summary>The error the item shows: its <c>Error</c>, "Has errors" for an <c>Invalid</c> item without one, or
    /// null when it shows none.</summary>
    public string? Error => ShownError.Of(Trigger, _findAll);

    /// <summary>The header's button, whose <c>aria-expanded</c> says whether the item is open.</summary>
    public IElement Trigger => _trigger();

    /// <summary>Whether the item is open.</summary>
    public bool IsExpanded => Trigger.GetAttribute("aria-expanded") == "true";

    private static IElement Find(string header, Func<string, IReadOnlyList<IElement>> findAll)
    {
        var triggers = findAll("button.tb-accordion__trigger")
            .Where(trigger => Choices.NameOf(trigger) == header || TitleTexts(trigger).Contains(header))
            .ToList();
        return triggers.Count == 1 ? triggers[0] : throw new InvalidOperationException(triggers.Count == 0
            ? $"No accordion item's header reads \"{header}\"."
            : $"{triggers.Count} accordion items' headers read \"{header}\".");
    }

    // An item's header comes before its panel, so the first trigger in the item is its own.
    private static IElement TriggerOf(IElement element) => element.Matches("button.tb-accordion__trigger") ? element
        : element.QuerySelector("button.tb-accordion__trigger")
            ?? throw new InvalidOperationException("The element isn't an accordion item or its header's button.");

    // In a header that shows a badge, any run of title text outside the badge also names the item, so a header with a
    // count is found by its title alone.
    private static IEnumerable<string> TitleTexts(IElement trigger) =>
        trigger.QuerySelector("[data-part=badge]") is null ? [] : trigger.QuerySelectorAll(".tb-accordion__title")
            .SelectMany(title => title.Descendants<IText>())
            .Where(text => text.ParentElement?.Closest("[data-part=badge]") is null)
            .Select(text => Notices.Collapsed(text.Data));

    /// <summary>Opens the item, if it's closed, and returns its panel. Throws for a disabled item that is closed.
    /// </summary>
    public async Task<IElement> ExpandAsync()
    {
        await SetAsync(true);
        return _findAll($"[id='{Trigger.GetAttribute("aria-controls")}']").Single();
    }

    /// <summary>Closes the item, if it's open. Throws for a disabled item that is open.</summary>
    public async Task CollapseAsync() => await SetAsync(false);

    private Task SetAsync(bool expanded)
    {
        var trigger = Trigger;
        if (trigger.GetAttribute("aria-expanded") == (expanded ? "true" : "false"))
        {
            return Task.CompletedTask;
        }

        return trigger.HasAttribute("disabled")
            ? throw new InvalidOperationException($"The accordion item \"{Choices.NameOf(trigger)}\" is disabled.")
            : trigger.ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}

using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbChip</c>, found by its text.</summary>
public sealed class TbChipLocator
{
    private readonly ILocator _chips;
    private readonly string _text;

    internal TbChipLocator(ILocator chips, string text) => (_chips, _text) = (chips, text);

    /// <summary>The chip, matched on all of its label's text, including any parts hidden from screen readers. This
    /// locator's methods find the chip by its accessible name instead, as bUnit does.</summary>
    public ILocator Element => _chips.Filter(new()
    {
        Has = _chips.Page.Locator("[data-part=label]", new() { HasTextRegex = Lookup.Whole(_text) }),
    });

    /// <summary>The chip's <c>Tone</c>, the color of what it means.</summary>
    public async Task<Tone> ToneAsync() => await Tones.OfAsync(await NamedAsync(), "tb-chip");

    /// <summary>Whether a chip that toggles is selected.</summary>
    public async Task<bool> IsSelectedAsync() =>
        await (await NamedAsync()).Locator("[data-part=action]").GetAttributeAsync("aria-pressed") == "true";

    /// <summary>Whether the chip is disabled.</summary>
    public async Task<bool> IsDisabledAsync() => await IsDisabledAsync(await NamedAsync());

    /// <summary>Clicks the chip, as a user does, once the page is interactive. A chip that toggles is selected or
    /// cleared and one with an <c>OnClick</c> runs it; either way the call waits until the app's handlers have run. One
    /// with only an <c>Href</c> follows its link. It throws for a chip that does nothing when clicked, a disabled chip,
    /// or one on a static page.</summary>
    public async Task ClickAsync()
    {
        var chip = await UnlockedAsync();
        var action = chip.Locator("[data-part=action]");
        var kind = await action.EvaluateAsync<string>("action => action.localName");
        if (kind is not ("button" or "a"))
        {
            throw new InvalidOperationException("This chip does nothing when clicked; give it an OnClick, an Href or a "
                + "SelectedChanged.");
        }

        var pressed = await action.GetAttributeAsync("aria-pressed");
        // A chip that only links has no count, so following its link doesn't wait.
        await Commit.CountedAsync(chip, "data-commits", async () =>
        {
            await action.ClickAsync();
            return true;
        });
        if (pressed is not null)
        {
            await Assertions.Expect(action).ToHaveAttributeAsync("aria-pressed", pressed == "true" ? "false" : "true");
        }
    }

    /// <summary>Presses the chip's remove button once the page is interactive, and waits until the app's
    /// <c>OnRemove</c> has run. A chip with no <c>OnRemove</c> has no remove button, so this throws, as it does for a
    /// disabled chip or one on a static page.</summary>
    public async Task RemoveAsync()
    {
        var chip = await UnlockedAsync();
        var remove = chip.Locator("[data-part=remove]");
        if (await remove.CountAsync() == 0)
        {
            throw new InvalidOperationException("This chip has no remove button; it shows only when OnRemove is set.");
        }

        await Commit.CountedAsync(chip, "data-commits", async () =>
        {
            await remove.ClickAsync();
            return true;
        });
    }

    // The chip whose label has this name, else Element, which waits for a chip still to come.
    private async Task<ILocator> NamedAsync() =>
        await Lookup.NamedAsync(_chips, _text, "[data-part=label]") is [var named, ..] ? named : Element;

    private static Task<bool> IsDisabledAsync(ILocator chip) =>
        chip.EvaluateAsync<bool>("chip => chip.classList.contains('tb-chip--disabled')");

    private async Task<ILocator> UnlockedAsync()
    {
        var chip = await NamedAsync();
        if (await IsDisabledAsync(chip))
        {
            throw new InvalidOperationException("This chip is disabled, so a user can't click it.");
        }

        if (await chip.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException("On a static page a chip's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        // A prerendered chip is replaced once the page is interactive, and its buttons would lose the click.
        await Ready.MarkedAsync(chip);
        return chip;
    }
}

/// <summary>A <c>TbChipGroup</c>, found by its <c>AriaLabel</c>, or the only one in the scope.</summary>
public sealed class TbChipGroupLocator(ILocator scope, string? name)
{
    /// <summary>The group's list.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.List, name)
        .And(scope.Locator(".tb-chip-group"));

    /// <summary>The chips' texts, in order.</summary>
    public async Task<IReadOnlyList<string>> ChipsAsync()
    {
        await Lookup.InPageAsync(Element);
        return await Lookup.NamesAsync(Element.Locator(".tb-chip [data-part=label]"));
    }

    /// <summary>The chip in the group whose text is this.</summary>
    public TbChipLocator Chip(string text) => new(Element.Locator(".tb-chip"), text);
}

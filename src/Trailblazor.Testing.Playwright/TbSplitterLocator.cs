using System.Globalization;
using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>The <c>TbSplitter</c> separator that resizes one pane, found by its name, such as "Resize Trails".
/// </summary>
public sealed class TbSplitterLocator(ILocator scope, string separator)
{
    /// <summary>The separator, whose <c>aria-valuenow</c> is the pane's size in percent.</summary>
    public ILocator Separator => scope.GetByRole(AriaRole.Separator, new() { Name = separator, Exact = true })
        .And(scope.Locator(".tb-splitter__separator"));

    /// <summary>The splitter around the separator, to assert on with <c>Expect</c>, take a screenshot of or check with
    /// axe.</summary>
    public ILocator Element => Splitter;

    // The nearest splitter around the separator is its own, even when splitters are nested.
    private ILocator Splitter => Separator.Locator(
        "xpath=ancestor::*[contains(concat(' ', normalize-space(@class), ' '), ' tb-splitter ')][1]");

    /// <summary>Resizes the pane to this percent with the separator's keys, as a keyboard user would, and waits until
    /// the app has the size. Throws while <c>StackBelow</c> has the splitter stacked, which hides its separators.
    /// </summary>
    public async Task ResizeAsync(int percent)
    {
        await ThrowIfStackedAsync();
        // The keys work once the splitter's script has attached.
        await Assertions.Expect(Splitter).ToHaveAttributeAsync("data-ready", "");
        var presses = await SeparatorKeys.PressesAsync(Separator, percent - await SizeAsync());
        await Separator.FocusAsync();
        foreach (var press in presses)
        {
            await Separator.Page.Keyboard.PressAsync(press);
        }

        // The app has the size once every report the keys sent has come back.
        await Assertions.Expect(Splitter).Not.ToHaveAttributeAsync("data-reporting", "");
        await Assertions.Expect(Separator).ToHaveAttributeAsync("aria-valuenow",
            percent.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The pane's size in percent, as the separator shows it; after <see cref="ResizeAsync"/>, the app has the
    /// same size.</summary>
    public async Task<int> SizeAsync() =>
        int.Parse(await Separator.GetAttributeAsync("aria-valuenow") ?? "", CultureInfo.InvariantCulture);

    /// <summary>Whether the pane that Enter on the separator collapses and restores is collapsed. That's the pane
    /// before the separator, or the one after it when the one before can't collapse; but while the pane before is
    /// open, a collapsed last pane after it comes first, so the pane can change after a toggle. Throws when neither
    /// pane can collapse.</summary>
    public async Task<bool> IsCollapsedAsync() => await (await ToggledPaneAsync()).GetAttributeAsync("data-collapsed")
        is not null;

    /// <summary>Collapses the pane that Enter on the separator collapses, if it's open, by pressing Enter as a keyboard
    /// user would, and waits until the app's <c>CollapsedChanged</c> has run. Throws when neither pane beside the
    /// separator can collapse, and while <c>StackBelow</c> has the splitter stacked.</summary>
    public Task CollapseAsync() => SetCollapsedAsync(true);

    /// <summary>Restores the pane that Enter on the separator restores, if it's collapsed, as
    /// <see cref="CollapseAsync"/> collapses it.</summary>
    public Task RestoreAsync() => SetCollapsedAsync(false);

    private async Task<ILocator> ToggledPaneAsync()
    {
        var id = await Separator.GetAttributeAsync("data-toggles")
            ?? throw new InvalidOperationException($"Neither pane beside \"{separator}\" can collapse.");
        return Splitter.Locator($"[id='{id}']");
    }

    // A stacked splitter hides its separators, and a hidden one would only show as a timeout.
    private async Task ThrowIfStackedAsync()
    {
        var label = separator.Replace("\\", "\\\\").Replace("\"", "\\\"");
        if (await scope.Locator($"[data-stacked] .tb-splitter__separator[aria-label=\"{label}\"]").CountAsync() > 0)
        {
            throw new InvalidOperationException($"\"{separator}\" is hidden while StackBelow has its splitter stacked; "
                + "use a viewport wide enough for the panes to sit side by side.");
        }
    }

    private async Task SetCollapsedAsync(bool collapsed)
    {
        await ThrowIfStackedAsync();
        // Enter works once the splitter's script has attached.
        await Assertions.Expect(Splitter).ToHaveAttributeAsync("data-ready", "");
        var pane = await ToggledPaneAsync();
        // A pane already as asked is left alone, so the app has nothing to answer.
        await Commit.CountedAsync(Splitter, "data-commits", async () =>
        {
            if (await pane.GetAttributeAsync("data-collapsed") is not null == collapsed)
            {
                return false;
            }

            await Separator.PressAsync("Enter");
            return true;
        });
        var marked = Assertions.Expect(pane);
        await (collapsed ? marked.ToHaveAttributeAsync("data-collapsed", "")
            : marked.Not.ToHaveAttributeAsync("data-collapsed", ""));
    }
}

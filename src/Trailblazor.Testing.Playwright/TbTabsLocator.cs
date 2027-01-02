using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbTabs</c>, found by its accessible name or a locator, or the only one in the scope.</summary>
public sealed class TbTabsLocator(ILocator scope, ILocator tabs)
{
    // An id goes on the tabs around the list, so the list is also looked for inside the match.
    private ILocator List => tabs.Locator("xpath=descendant-or-self::*[@role='tablist'][1]")
        .And(scope.Locator("[role=tablist]"));

    /// <summary>The tabs, around their list and panels.</summary>
    public ILocator Element => Scope.Closest(List, "tb-tabs");

    /// <summary>The helpers inside the panel of the tab with this name, such as
    /// <c>page.Tb().Tabs().Panel("Route").TextField("Start")</c>, so a field that every panel has can be told apart.
    /// Only the selected tab's panel is visible, so select the tab before using its fields.</summary>
    public TrailblazorPage Panel(string tab) => new(PanelElement(tab));

    /// <summary>The panel of the tab with this name, to assert on what it shows.</summary>
    public ILocator PanelElement(string tab) => List.Locator("xpath=../*[@role='tabpanel']")
        .And(scope.GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true, IncludeHidden = true }));

    /// <summary>The tabs' texts, in order.</summary>
    public async Task<IReadOnlyList<string>> TabsAsync() =>
        await Lookup.NamesAsync(List.GetByRole(AriaRole.Tab));

    /// <summary>The selected tab's text.</summary>
    public async Task<string?> SelectedAsync()
    {
        var selected = List.Locator("[role=tab][aria-selected=true]");
        return await selected.CountAsync() == 0 ? null : await selected.EvaluateAsync<string>(Lookup.Name);
    }

    /// <summary>The error the tab with this name shows: its <c>Error</c>, "Has errors" for an <c>Invalid</c> tab
    /// without one, or null when it shows none.</summary>
    public Task<string?> ErrorOfAsync(string tab) =>
        ShownError.OfAsync(List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }));

    /// <summary>Whether the tab with this name is disabled.</summary>
    public Task<bool> IsDisabledAsync(string tab) =>
        List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).IsDisabledAsync();

    /// <summary>Clicks the tab with this name and waits until it is selected and the app has run its callbacks, such
    /// as <c>ActiveKeyChanged</c> and the tab's <c>OnClick</c>. When the tabs' <c>CanChange</c> opens a dialog to ask,
    /// this returns once the dialog opens, so the test can answer it. Throws when the tab stays unselected, as when
    /// <c>CanChange</c> refuses it.</summary>
    public async Task SelectAsync(string tab)
    {
        // Clicks on the tabs reach the server only once the page is interactive, which data-ready marks.
        await Ready.MarkedAsync(List);
        var button = List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true });
        await Commit.WaitAsync(List, async () =>
        {
            await button.ClickAsync();
            return true;
        });
        // The click's commit comes with the render that selects the tab, unless a dialog the click opened is asking.
        if (await button.GetAttributeAsync("aria-selected") == "true"
            || await Scope.Document(List).Locator("dialog[open]:not([data-tb-open-before])").CountAsync() > 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"The tab \"{tab}\" wasn't selected: it's disabled, or the tabs' CanChange refused it.");
    }

    /// <summary>Clicks the add button that follows the tab list and waits until the app's <c>OnAdd</c> has run.
    /// </summary>
    public async Task AddAsync()
    {
        await Ready.MarkedAsync(List);
        await Commit.WaitAsync(List, async () =>
        {
            await List.Locator("xpath=../*[@class='tb-tabs__actions']").Locator("[data-part=add]").ClickAsync();
            return true;
        });
    }

    /// <summary>Moves the tab with this name to <paramref name="index"/>, counting from 0, with Alt+Shift and the keys
    /// as a user would: Home or End for the first or last place, else the arrow along the list a place at a time, so
    /// the tabs' <c>OnReorder</c> sees each step. Waits for each step's answer and for the tabs to show the app's new
    /// order, and a step the app doesn't make ends the move. Throws when the tabs aren't <c>Reorderable</c>, the tab
    /// is disabled, or <paramref name="index"/> is past the last tab.</summary>
    public async Task MoveAsync(string tab, int index)
    {
        await ThrowIfItCannotMoveAsync(tab);
        var tabs = List.GetByRole(AriaRole.Tab);
        var button = List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true });
        var last = await tabs.CountAsync() - 1;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, last);
        // The arrow keys follow the list: Up and Down in a column, and Left and Right in a row, swapped in
        // right-to-left text.
        var (back, forward) = await List.EvaluateAsync<string>("list => list.getAttribute('aria-orientation') === "
            + "'vertical' ? 'column' : getComputedStyle(list).direction") switch
        {
            "column" => ("ArrowUp", "ArrowDown"),
            "rtl" => ("ArrowRight", "ArrowLeft"),
            _ => ("ArrowLeft", "ArrowRight"),
        };
        var from = await PlaceAsync(button);
        while (from != index)
        {
            var key = index == 0 ? "Home" : index == last ? "End" : index < from ? back : forward;
            await StepAsync(() => button.PressAsync($"Alt+Shift+{key}"));
            var now = await PlaceAsync(button);
            if (now == from || key is "Home" or "End")
            {
                return;
            }

            from = now;
        }
    }

    /// <summary>Right-clicks the tab with this name and clicks the item with this name in the menu of moves that opens,
    /// such as "Move to the start". Waits for the app's answer and for the tabs to show its new order, or until a
    /// dialog opens, in case <c>OnReorder</c> asks with one. Throws when the tabs aren't <c>Reorderable</c>, the tab or
    /// the item is disabled, or the app gives any of them a <c>data-context-key</c> for a context menu of its own, which
    /// <c>ContextMenu()</c> finds.</summary>
    public async Task ChooseFromTabMenuAsync(string tab, string item)
    {
        await ThrowIfItCannotMoveAsync(tab);
        if (await List.GetAttributeAsync("data-keyed-only") is null)
        {
            throw new InvalidOperationException("The tabs have no menu of moves, because the app gives one of them a "
                + "data-context-key for its own context menu. Use ContextMenu() to open that one.");
        }

        var button = List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true });
        await StepAsync(() => new TbContextMenuLocator(scope, List, button, named: true).ChooseAsync(item));
    }

    private async Task ThrowIfItCannotMoveAsync(string tab)
    {
        await Ready.MarkedAsync(List);
        if (await List.GetAttributeAsync("data-reorderable") is null)
        {
            throw new InvalidOperationException("The tabs can't be moved: they aren't Reorderable, or the page isn't "
                + "interactive.");
        }

        if (await IsDisabledAsync(tab))
        {
            throw new InvalidOperationException($"The tab \"{tab}\" is disabled, so it can't be moved.");
        }
    }

    // Asks for one move and waits for the app's answer.
    private async Task StepAsync(Func<Task> ask)
    {
        // The script ignores a move until the answer to the last one has reached it.
        await Assertions.Expect(List).Not.ToHaveAttributeAsync("data-moving", "");
        await Commit.WaitAsync(List, async () =>
        {
            await ask();
            return true;
        });
        // The app's answer moves the tabs in its markup, which the tabs' script reports before the tabs follow.
        await Retry.UntilAsync(List, () => List.EvaluateAsync<bool>(InMarkupOrder), done => done,
            "the tabs", "in the app's order", _ => "not yet");
    }

    // Whether the tabs show in the order the app renders them, which their hidden anchors keep. Tabs nested in a
    // panel leave anchors too, but have no tab in this list.
    private const string InMarkupOrder = """
        list => {
            const tabs = [...list.querySelectorAll(':scope > [role=tab]')].map(tab => tab.id);
            const anchors = [...list.parentElement.querySelectorAll('[data-part=tab-anchor]')]
                .map(anchor => anchor.dataset.tab).filter(id => tabs.includes(id));
            return tabs.join(' ') === anchors.join(' ');
        }
        """;

    private static Task<int> PlaceAsync(ILocator tab) =>
        tab.EvaluateAsync<int>("tab => [...tab.parentElement.children].indexOf(tab)");

    /// <summary>Clicks the close mark of the tab with this name and waits until the tab's <c>OnClose</c> has run.
    /// </summary>
    public async Task CloseAsync(string tab)
    {
        await Ready.MarkedAsync(List);
        await Commit.WaitAsync(List, async () =>
        {
            await List.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).Locator("[data-part=close]")
                .ClickAsync();
            return true;
        });
    }
}

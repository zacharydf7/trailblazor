using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbContextMenu</c>, found by its menu's <c>AriaLabel</c> or from an element it opens on.</summary>
public sealed class TbContextMenuLocator
{
    private readonly ILocator _scope;
    private readonly ILocator _target;
    private readonly ILocator _at;
    private readonly bool _named;

    internal TbContextMenuLocator(ILocator scope, ILocator target, ILocator at, bool named) =>
        (_scope, _target, _at, _named) = (scope, target, at, named);

    private const string KeyedOnly = "This context menu opens only on elements with a data-context-key; give On the "
        + "key of the element to open it on.";

    /// <summary>The area the menu opens on.</summary>
    public ILocator Element => _target;

    internal static TbContextMenuLocator Named(ILocator scope, string? name)
    {
        var target = name is null ? scope.Locator(".tb-context-menu[data-part=target]")
            : scope.GetByRole(AriaRole.Menu, new() { Name = name, Exact = true, IncludeHidden = true })
                .And(scope.Locator(".tb-context-menu[data-part=target] > [role=menu]")).Locator("xpath=parent::*");
        return new(scope, target, target, name is not null);
    }

    /// <summary>The same context menu, opened on the element inside it with this <c>data-context-key</c>, such as a
    /// row's id: <c>page.Tb().ContextMenu().On("ridge-loop").ChooseAsync("Delete")</c>.</summary>
    public TbContextMenuLocator On(string key) =>
        new(_scope, _target, _target.Locator($"[data-context-key=\"{Css(key)}\"]").First, _named);

    /// <summary>The same context menu, opened on this element inside it, such as
    /// <c>page.GetByText("Ridge loop")</c>. With no name given, it's the context menu that opens on the element: the
    /// nearest one around it, skipping a <c>KeyedOnly</c> one unless the element is in one of its keyed elements.
    /// </summary>
    public TbContextMenuLocator On(ILocator element) => _named ? new(_scope, _target, element, _named)
        : new(_scope, element.Locator($"xpath=({AreasAround})[last()]"), element, _named);

    private const string Area = "*[contains(concat(' ', normalize-space(@class), ' '), ' tb-context-menu ')]";

    // The areas whose menus could open on an element, outermost first: those that open anywhere, and the nearest one
    // around the keyed element it's in, unless that key is empty, as on a scheduler's event with no menu of its own.
    // The outermost of all is there too, so an area that can't open can say why.
    private const string AreasAround = $"ancestor-or-self::{Area}[not(@data-keyed-only)]"
        + $" | ancestor-or-self::*[@data-context-key][1][@data-context-key != '']/ancestor::{Area}[1]"
        + $" | ancestor-or-self::{Area}[last()]";

    /// <summary>The names of the menu's items in order, including those that open a submenu. Give the names that lead to
    /// a submenu, as in <c>ItemsAsync("Move to")</c>, to read its items instead. Right-clicks the element
    /// as <see cref="ChooseAsync"/> does and closes the menu again, so the app's <c>OpenChanged</c> runs for both. Throws
    /// as <see cref="ChooseAsync"/> does for a menu that can't open or a submenu it doesn't have.</summary>
    public Task<IReadOnlyList<string>> ItemsAsync(params string[] submenus) => ReadAsync(async menu =>
        await TbMenuLocator.NamesAsync(await TbMenuLocator.ListAtAsync(_scope, menu, submenus)));

    /// <summary>Whether the item with this name, through the submenus named before it, is disabled. Opens the menu and
    /// closes it again, as <see cref="ItemsAsync"/> does.</summary>
    public Task<bool> IsDisabledAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return ReadAsync(async menu => await (await TbMenuLocator.ItemAtAsync(_scope, menu, path))
            .GetAttributeAsync("aria-disabled") == "true");
    }

    /// <summary>Right-clicks the element and clicks the menu item with this name, through the submenus named before
    /// it, as in <c>ChooseAsync("Move to", "Archive")</c>. Waits until the app has run the item's handler and the
    /// menu's <c>OpenChanged</c> for the open and the close, or until a dialog opens, in case the handler awaits the
    /// dialog's answer. Throws for a disabled context menu or item, for a <c>KeyedOnly</c> one opened outside its
    /// keyed elements, and on a statically rendered page, where the browser's own menu opens instead.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await TbMenuLocator.ChooseFromAsync(_scope, await OpenAsync(), path);
    }

    private async Task<T> ReadAsync<T>(Func<ILocator, Task<T>> read)
    {
        var menu = await OpenAsync();
        try
        {
            return await read(menu);
        }
        finally
        {
            await CloseAsync(menu);
        }
    }

    private static async Task CloseAsync(ILocator menu)
    {
        await Commit.ToggledAsync(menu, async () =>
        {
            await menu.PressAsync("Escape");
            return true;
        });
        await Assertions.Expect(menu).ToBeHiddenAsync();
    }

    private async Task<ILocator> OpenAsync()
    {
        if (await _target.GetAttributeAsync("data-static") is not null)
        {
            throw new InvalidOperationException(
                "This context menu is on a static page, where the browser's own menu opens; render it on an "
                + "interactive page.");
        }

        if (await _target.GetAttributeAsync("data-disabled") is not null)
        {
            throw new InvalidOperationException("This context menu is disabled.");
        }

        // A tab list can't hold its menu, which is beside it and has the mark.
        var beside = await _target.GetAttributeAsync("role") == "tablist";
        var menu = _target.Locator(beside ? "xpath=../*[@role='menu']" : ":scope > [role=menu]");
        await Ready.MarkedAsync(beside ? menu : _target);
        // The element can render after the area turns ready, as rows the app loads do.
        try
        {
            await Assertions.Expect(_at).Not.ToHaveCountAsync(0);
        }
        catch (PlaywrightException exception)
        {
            throw new InvalidOperationException(
                "The context menu has no element to open on; check the key or element given to On.", exception);
        }

        if (await _target.GetAttributeAsync("data-keyed-only") is not null
            && await _at.EvaluateAsync<bool>(HasNoKey, await _target.ElementHandleAsync()))
        {
            throw new InvalidOperationException(KeyedOnly);
        }

        // A data-open left from the last opening would pass the wait below before this opening's items are drawn.
        if (await Scope.IsOpenAsync(menu))
        {
            await CloseAsync(menu);
        }

        await Assertions.Expect(menu).Not.ToHaveAttributeAsync("data-open", "");
        // The menu closes as the page scrolls, so a scroll that brings the element into view would close it as it opens.
        await _at.ScrollIntoViewIfNeededAsync();
        await Commit.ToggledAsync(menu, async () =>
        {
            if (!await _at.EvaluateAsync<bool>(RightClickCoveredSlot))
            {
                await _at.ClickAsync(new() { Button = MouseButton.Right });
            }

            return true;
        });
        await Assertions.Expect(menu).ToHaveAttributeAsync("data-open", "");
        return menu;
    }

    // Whether the nearest key of this context menu around the element is missing or empty. A key inside a context menu
    // nested in this one is that menu's.
    private const string HasNoKey = """
        (at, area) => {
            let keyed = at.closest('[data-context-key]');
            while (keyed && ![area, keyed].includes(keyed.closest('.tb-context-menu'))) {
                keyed = keyed.parentElement.closest('[data-context-key]');
            }

            return !keyed?.dataset.contextKey;
        }
        """;

    // An event can cover the middle of a scheduler's slot, where a click would open the event's menu. Then the slot
    // gets the right-click itself.
    private const string RightClickCoveredSlot = """
        at => {
            const box = at.getBoundingClientRect();
            const point = { clientX: box.left + box.width / 2, clientY: box.top + box.height / 2 };
            const covered = at.matches('.tb-scheduler [role=gridcell]') && document
                .elementFromPoint(point.clientX, point.clientY)?.closest('[data-part=event], [data-part=more]');
            if (covered) {
                at.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, ...point }));
            }

            return Boolean(covered);
        }
        """;

    private static string Css(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");
}

using AngleSharp.Dom;
using Bunit;
using Trailblazor.Internal.Events;

namespace Trailblazor.Testing;

/// <summary>A <c>TbContextMenu</c>, found by its menu's name.</summary>
public sealed class TbContextMenuDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;
    private readonly string _key;

    internal TbContextMenuDriver(Func<IElement> find, ScriptCalls scripts, string key = "") =>
        (_find, _scripts, _key) = (find, scripts, key);

    /// <summary>The area the menu opens on.</summary>
    public IElement Element => _find();

    /// <summary>The same context menu, opened on the element inside it with this <c>data-context-key</c>, such as a
    /// row's id: <c>cut.Tb().ContextMenu().On("ridge-loop").ChooseAsync("Delete")</c>.</summary>
    public TbContextMenuDriver On(string key) => new(_find, _scripts, key);

    /// <summary>The names of the menu's items in order, including those that open a submenu. Give the names that lead to
    /// a submenu, as in <c>ItemsAsync("Move to")</c>, to read its items instead. Opens the menu as
    /// <see cref="ChooseAsync"/> does and closes it again, so the app's <c>OpenChanged</c> runs for both. Throws as
    /// <see cref="ChooseAsync"/> does for a menu that can't open or a submenu it doesn't have.</summary>
    public Task<IReadOnlyList<string>> ItemsAsync(params string[] submenus) =>
        ReadAsync(() => TbMenuDriver.NamesIn(ListAt(submenus)));

    /// <summary>Whether the item with this name, through the submenus named before it, is disabled. Opens the menu and
    /// closes it again, as <see cref="ItemsAsync"/> does.</summary>
    public Task<bool> IsDisabledAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return ReadAsync(() => Choices.IsDisabled(TbMenuDriver.Find(ListAt(path[..^1]), path[^1], TbMenuDriver.AnyItem,
            "item")));
    }

    /// <summary>Opens the menu as a right-click would and clicks the item with this name, through the submenus named
    /// before it, as in <c>ChooseAsync("Move to", "Archive")</c>. A link item also takes the test's
    /// <c>NavigationManager</c> to its address, unless it opens in a new tab. The menu closes once the
    /// item's handler has started, unless the item has <c>KeepOpen</c>. Throws for a disabled context menu or item, a
    /// key or name it doesn't have, a <c>KeyedOnly</c> one opened without a key, or a static page, where the browser's
    /// own menu opens instead.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        await OpenAsync();
        var item = TbMenuDriver.Find(ListAt(path[..^1]), path[^1], TbMenuDriver.Choosable, "item");
        var target = _find();
        await TbMenuDriver.ChooseItemAsync(_scripts, target, Menu(target), item);
        _scripts.Follow(item);
    }

    private async Task<T> ReadAsync<T>(Func<T> read)
    {
        await OpenAsync();
        try
        {
            return read();
        }
        finally
        {
            await ToggleAsync(false);
        }
    }

    private async Task OpenAsync()
    {
        var target = _find();
        if (target.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("This context menu is on a static page, where the browser's own menu "
                + "opens; render it on an interactive page.");
        }

        if (target.HasAttribute("data-disabled"))
        {
            throw new InvalidOperationException("This context menu is disabled.");
        }

        if (_key.Length == 0 && target.HasAttribute("data-keyed-only"))
        {
            throw new InvalidOperationException("This context menu opens only on elements with a data-context-key; "
                + "give On the key of the element to open it on.");
        }

        if (_key.Length > 0 && !target.QuerySelectorAll("[data-context-key]")
            .Any(element => element.GetAttribute("data-context-key") == _key))
        {
            throw new InvalidOperationException($"The context menu has no element with the key \"{_key}\".");
        }

        // If an item kept the menu open, a right-click closes it, then opens it again.
        if (Menu(target).HasAttribute("data-open"))
        {
            await ToggleAsync(false);
        }

        // The menu's script asks for another key's items the same way before it shows them.
        if (Menu(target).GetAttribute("data-key") != _key)
        {
            await target.TriggerEventAsync("ontbcontextmenuopen", new ContextMenuOpenEventArgs { Key = _key });
        }

        await ToggleAsync(true);
    }

    private async Task ToggleAsync(bool open)
    {
        var events = _scripts.Menu(Menu(_find()).Id);
        await _scripts.InvokeAsync(() => events.OnToggle(open));
    }

    // The open menu's list, or the one reached through these submenus.
    private IElement ListAt(string[] submenus)
    {
        var target = _find();
        var list = Menu(target);
        foreach (var name in submenus)
        {
            var opener = TbMenuDriver.Find(list, name, "[data-part=submenu-trigger]", "submenu");
            list = target.QuerySelector($"[id='{opener.GetAttribute("aria-controls")}']")!;
        }

        return list;
    }

    // A tab list can't hold its menu, which is beside it.
    internal static IElement Menu(IElement target) =>
        (target.GetAttribute("role") == "tablist" ? target.ParentElement! : target).Children
            .Single(child => child.GetAttribute("role") == "menu");
}

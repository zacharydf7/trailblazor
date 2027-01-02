using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbTabs</c>, found by its accessible name or its element.</summary>
public sealed class TbTabsDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbTabsDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The tabs, around their list and panels.</summary>
    public IElement Element => _find().Closest(".tb-tabs")!;

    /// <summary>The helpers inside the panel of the tab with this text, such as
    /// <c>cut.Tb().Tabs().Panel("Route").TextField("Start")</c>, so a field that every panel has can be told apart.
    /// Throws when the tab's panel isn't in the markup, as happens for a panel not yet shown unless
    /// <c>RenderAllPanels</c> is set.</summary>
    public TrailblazorMarkup Panel(string tab) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => PanelElement(tab));

    /// <summary>The panel of the tab with this text, to assert on what it shows. Throws when the panel isn't in the
    /// markup, as <see cref="Panel"/> does.</summary>
    public IElement PanelElement(string tab) =>
        Find(tab).GetAttribute("aria-controls") is { } panel ? _findAll($"[id='{panel}']").Single()
            : throw new InvalidOperationException($"The panel of the tab \"{tab}\" isn't in the markup; select the "
                + "tab first, or set RenderAllPanels.");

    /// <summary>The tabs' texts, in order.</summary>
    public IReadOnlyList<string> Tabs =>
        _find().QuerySelectorAll("[role=tab]").Select(Choices.NameOf).ToList();

    /// <summary>The selected tab's text.</summary>
    public string? Selected =>
        _find().QuerySelector("[role=tab][aria-selected=true]") is { } tab ? Choices.NameOf(tab) : null;

    /// <summary>The error the tab with this text shows: its <c>Error</c>, "Has errors" for an <c>Invalid</c> tab
    /// without one, or null when it shows none.</summary>
    public string? ErrorOf(string tab) => ShownError.Of(Find(tab), _findAll);

    /// <summary>Whether the tab with this text is disabled. Throws when no tab has it.</summary>
    public bool IsDisabled(string tab) => Choices.IsDisabled(Find(tab));

    /// <summary>Selects the tab with this text, as clicking it does. Throws when the tab stays unselected, as when the
    /// tabs' <c>CanChange</c> refuses it.</summary>
    public async Task SelectAsync(string tab)
    {
        await Find(tab).ClickAsync(new MouseEventArgs { Detail = 1 });
        if (Find(tab).GetAttribute("aria-selected") != "true")
        {
            throw new InvalidOperationException(
                $"The tab \"{tab}\" wasn't selected: it's disabled, or the tabs' CanChange refused it.");
        }
    }

    /// <summary>Closes the tab with this text, as clicking its close mark does. Throws for a tab that can't be closed.
    /// </summary>
    public async Task CloseAsync(string tab) =>
        await (Find(tab).QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException($"The tab \"{tab}\" can't be closed."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Clicks the add button that follows the tab list. Throws for tabs with no add button.</summary>
    public async Task AddAsync()
    {
        var add = _find().ParentElement?.Children.FirstOrDefault(cell => cell.ClassName == "tb-tabs__actions")
            ?.QuerySelector("[data-part=add]");
        await (add ?? throw new InvalidOperationException("The tabs have no add button."))
            .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Moves the tab with this text to <paramref name="index"/>, counting from 0, as Alt+Shift and the keys
    /// on it do: Home or End for the first or last place, else a place at a time, so the tabs' <c>OnReorder</c> sees
    /// each step. After each step, the tabs take the order the app renders them in, as the browser reports it. A step
    /// the app doesn't make ends the move. Throws when the tabs aren't <c>Reorderable</c>, the tab is disabled, or
    /// <paramref name="index"/> is past the last tab.</summary>
    public async Task MoveAsync(string tab, int index)
    {
        ThrowIfItCannotMove(tab);
        var count = Headers().Count;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        var order = _scripts.Tabs(Find(tab).Id!);
        var from = Headers().IndexOf(Find(tab));
        while (from != index)
        {
            var key = index == 0 ? "Home" : index == count - 1 ? "End" : index < from ? "ArrowUp" : "ArrowDown";
            var header = Find(tab);
            await _scripts.InvokeAsync(() => order.OnMove(header.Id!, key, NameOf(header), "keyboard"));
            await _scripts.InvokeAsync(() => order.OnReorder(AnchorOrder()));
            var now = Headers().IndexOf(Find(tab));
            if (now == from || key is "Home" or "End")
            {
                return;
            }

            from = now;
        }
    }

    /// <summary>Opens the menu of moves of the tab with this text, as a right-click does, and clicks the item with this
    /// name, such as "Move to the start". The tabs then take the order the app renders them in, as the browser reports
    /// it. Throws when the tabs aren't <c>Reorderable</c>, the tab or the item is disabled, or the app gives any of them a
    /// <c>data-context-key</c> for a context menu of its own, which <c>ContextMenu()</c> finds.</summary>
    public async Task ChooseFromTabMenuAsync(string tab, string item)
    {
        ThrowIfItCannotMove(tab);
        if (!_find().HasAttribute("data-keyed-only"))
        {
            throw new InvalidOperationException("The tabs have no menu of moves, because the app gives one of them a "
                + "data-context-key for its own context menu. Use ContextMenu() to open that one.");
        }

        var header = Find(tab);
        var order = _scripts.Tabs(header.Id!);
        await new TbContextMenuDriver(_find, _scripts, header.Id!).ChooseAsync(item);
        // The item asks the tabs' script to make its move.
        var key = TbMenuDriver.Find(TbContextMenuDriver.Menu(_find()), item, TbMenuDriver.Choosable, "item")
            .GetAttribute("data-move")!;
        await _scripts.InvokeAsync(() => order.OnMove(header.Id!, key, NameOf(header), "pointer"));
        await _scripts.InvokeAsync(() => order.OnReorder(AnchorOrder()));
    }

    private void ThrowIfItCannotMove(string tab)
    {
        if (!_find().HasAttribute("data-reorderable"))
        {
            throw new InvalidOperationException("The tabs can't be moved: they aren't Reorderable, or the page isn't "
                + "interactive.");
        }

        if (IsDisabled(tab))
        {
            throw new InvalidOperationException($"The tab \"{tab}\" is disabled, so it can't be moved.");
        }
    }

    private List<IElement> Headers() => [.. _find().QuerySelectorAll("[role=tab]")];

    // The tabs' ids in the order the app renders them, which the tabs script reports as their markup order. Tabs
    // nested in a panel leave anchors too, but have no header in this list.
    private string[] AnchorOrder()
    {
        var ids = Headers().Select(header => header.Id).ToHashSet();
        return [.. _find().ParentElement!.QuerySelectorAll("[data-part=tab-anchor]")
            .Select(anchor => anchor.GetAttribute("data-tab")!).Where(ids.Contains)];
    }

    // A tab's name as screen readers read it, without its icon and close mark.
    private static string NameOf(IElement header)
    {
        var copy = (IElement)header.Clone();
        foreach (var hidden in copy.QuerySelectorAll("[aria-hidden=true]"))
        {
            hidden.Remove();
        }

        return copy.TextContent.Trim();
    }

    private IElement Find(string tab) =>
        _find().QuerySelectorAll("[role=tab]").SingleOrDefault(element => Choices.NameOf(element) == tab)
            ?? throw new InvalidOperationException($"No tab reads \"{tab}\".");
}

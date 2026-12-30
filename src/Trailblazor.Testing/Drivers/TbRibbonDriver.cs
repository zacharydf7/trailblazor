using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRibbon</c>, found by its <c>AriaLabel</c>.</summary>
public sealed class TbRibbonDriver
{
    private readonly Func<IElement> _find;
    private readonly TbTabsDriver _tabs;

    internal TbRibbonDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
    {
        _find = find;
        _tabs = new(() => find().QuerySelector(":scope > .tb-tabs > [role=tablist]")!, findAll, scripts);
    }

    /// <summary>The ribbon.</summary>
    public IElement Element => _find();

    /// <summary>The tabs' titles, in order.</summary>
    public IReadOnlyList<string> Tabs => _tabs.Tabs;

    /// <summary>The selected tab's title.</summary>
    public string? Selected => _tabs.Selected;

    /// <summary>Selects the tab with this title, as clicking it does.</summary>
    public Task SelectAsync(string tab) => _tabs.SelectAsync(tab);

    /// <summary>The names of the selected tab's groups, in order.</summary>
    public IReadOnlyList<string> Groups => Own(Commands?.QuerySelectorAll("[data-part=group-label]"))
        .Select(Choices.NameOf).ToList();

    /// <summary>Whether the ribbon is collapsed to its tabs.</summary>
    public bool IsCollapsed => _find().HasAttribute("data-collapsed");

    /// <summary>Collapses the ribbon to its tabs with its collapse button, unless it already is. Throws for a ribbon
    /// without <c>Collapsible</c>, which has no such button, or on a static page.</summary>
    public Task CollapseAsync() => SetCollapsedAsync(true);

    /// <summary>Shows a collapsed ribbon's commands again with its collapse button, unless they already show. Throws
    /// for a ribbon without <c>Collapsible</c>, which has no such button, or on a static page.</summary>
    public Task ExpandAsync() => SetCollapsedAsync(false);

    private async Task SetCollapsedAsync(bool collapsed)
    {
        if (_find().HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon can't collapse; render the page "
                + "interactively to collapse it.");
        }

        var button = Own(_find().QuerySelectorAll("[data-part=collapse]")).FirstOrDefault()
            ?? throw new InvalidOperationException(
                "The ribbon has no collapse button; set Collapsible to give it one.");
        if (IsCollapsed != collapsed)
        {
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Whether the button with this name in the selected tab is disabled. Throws for a name the selected tab
    /// doesn't have.</summary>
    public bool IsDisabled(string button) => Choices.IsDisabled(Button(button));

    /// <summary>Clicks the button with this name in the selected tab, as a user does. Throws for a disabled button,
    /// a name the selected tab doesn't have, or a static page, where the buttons do nothing. bUnit runs no script, so
    /// a collapsed ribbon's button is clicked directly, without showing its commands first.</summary>
    public async Task ClickAsync(string button)
    {
        var only = Button(button);
        if (only.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon's buttons do nothing; render the page "
                + "interactively to use them.");
        }

        if (Choices.IsDisabled(only))
        {
            throw new InvalidOperationException($"The ribbon button \"{button}\" is disabled.");
        }

        await only.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    private IElement Button(string name)
    {
        // Leaves out a menu's items, which are <button> elements with a menu item role, and the buttons that groups
        // collapse into, which only a browser shows.
        var all = Commands?.QuerySelectorAll("button:not([role], [data-part=group-button]), button[role=button]");
        var buttons = Own(all).Where(found => Choices.NameOf(found) == name).ToList();
        return buttons.Count == 1 ? buttons[0] : throw new InvalidOperationException(buttons.Count == 0
            ? $"The ribbon's selected tab has no button named \"{name}\"."
            : $"The ribbon's selected tab has {buttons.Count} buttons named \"{name}\".");
    }

    /// <summary>Follows these key tips in turn, as pressing Alt and then each key does: a tab's selects the tab, and
    /// a button's clicks it, in the selected tab or beside the tabs. Each call starts from Alt. bUnit runs no
    /// script, so no badge shows, a group's key tip opens nothing, and a field's moves no focus. Throws for a key
    /// tip the ribbon doesn't have at that point, for a key after the one that chose a command, for a disabled
    /// control, and on a static page, where key tips don't work.</summary>
    public async Task PressKeyTipsAsync(params string[] keyTips)
    {
        var root = _find();
        if (root.HasAttribute("data-static"))
        {
            throw new InvalidOperationException("On a static page the ribbon has no key tips; render the page "
                + "interactively to use them.");
        }

        var inTab = false;
        var ended = false;
        foreach (var keyTip in keyTips)
        {
            if (ended)
            {
                throw new InvalidOperationException(
                    $"Key tips end once a command is chosen, so \"{keyTip}\" has nothing to reach.");
            }

            var showing = inTab ? Own(Commands?.QuerySelectorAll("[data-key-tip]")) : BesideTheCommands();
            var control = showing.FirstOrDefault(found => string.Equals(found.GetAttribute("data-key-tip"),
                    keyTip, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(inTab
                    ? $"The ribbon's selected tab has no key tip \"{keyTip}\"."
                    : $"The ribbon has no key tip \"{keyTip}\" on its tabs or beside them.");
            if (Choices.IsDisabled(control))
            {
                throw new InvalidOperationException($"The ribbon control with the key tip \"{keyTip}\" is disabled.");
            }

            // A tab's key and a collapsed group's leave the key tips showing, and any other key ends them.
            var isTab = control.GetAttribute("role") == "tab";
            inTab |= isTab;
            ended = !isTab && control.GetAttribute("data-part") != "group-button";
            // An element around a field has nothing to click.
            if (control.LocalName == "button")
            {
                await control.ClickAsync(new MouseEventArgs { Detail = 1 });
            }
        }
    }

    // The controls with key tips in the tabs' row: the tabs, and what sits before and after them.
    private IEnumerable<IElement> BesideTheCommands()
    {
        var root = _find();
        return Own(root.QuerySelectorAll("[data-key-tip]"))
            .Where(control => control.Closest("[role=tabpanel]") is not { } panel || !root.Contains(panel));
    }

    // What is inside a ribbon that is itself inside this one, as in a dialog written in a group, isn't this ribbon's.
    private IEnumerable<IElement> Own(IEnumerable<IElement>? found)
    {
        var root = _find();
        return (found ?? []).Where(element => element.Closest(".tb-ribbon") == root);
    }

    // The selected tab's row of commands: the other tabs' rows stay in the markup, hidden, once they have been shown.
    // The path starts at the ribbon, so a tab panel around the ribbon isn't taken for one of its own.
    private IElement? Commands => _find()
        .QuerySelector(":scope > .tb-tabs > [role=tabpanel]:not([hidden]) > [data-part=commands]");
}

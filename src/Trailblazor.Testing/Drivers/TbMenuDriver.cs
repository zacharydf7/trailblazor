using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbMenu</c>, found by its trigger's name or its trigger.</summary>
public sealed class TbMenuDriver
{
    internal const string Choosable = "[role=menuitem]:not([data-part=submenu-trigger]), [role=menuitemcheckbox], "
        + "[role=menuitemradio]";

    internal const string AnyItem = "[role=menuitem], [role=menuitemcheckbox], [role=menuitemradio]";

    internal const string Triggers = "[aria-haspopup=menu][data-part=trigger]";

    private readonly Func<IElement> _trigger;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbMenuDriver(Func<IElement> trigger, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_trigger, _findAll, _scripts) = (trigger, findAll, scripts);

    internal TbMenuDriver(string trigger, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        : this(() => Named(trigger, findAll), findAll, scripts)
    {
    }

    /// <summary>The menu, around its trigger and its list.</summary>
    public IElement Element => Trigger().Closest(".tb-menu")!;

    /// <summary>Whether the menu is open. Its items can be in the markup either way, so this reads the menu's own state.
    /// </summary>
    public bool IsOpen => !Waits(Trigger()) && ListOf(Trigger()).HasAttribute("data-open");

    /// <summary>Opens the menu, as clicking its trigger does. An open menu is left as it is. Throws for a disabled
    /// menu, or one on a static page, which opens natively, without the script that tells the app it's open.</summary>
    public async Task OpenAsync() => await SetOpenAsync(true);

    /// <summary>Closes the menu, as pressing Escape does. A closed menu is left as it is. Throws for an open menu on
    /// a static page, as <see cref="OpenAsync"/> does.</summary>
    public async Task CloseAsync() => await SetOpenAsync(false);

    /// <summary>Clicks the item with this name, through the submenus named before it, as in
    /// <c>ChooseAsync("Export", "PDF")</c>. A checkbox or radio item is clicked the same way, and a link item also
    /// takes the test's <c>NavigationManager</c> to its address, unless it opens in a new tab. An open menu closes once
    /// the item's handler has started, unless the item has <c>KeepOpen</c>. Throws for a disabled menu, submenu or
    /// item, a name the menu doesn't have, or a button item on a static page, where only links work.</summary>
    public async Task ChooseAsync(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        var trigger = await DrawnAsync(EnabledTrigger);
        var item = Find(ListAt(trigger, path[..^1]), path[^1], Choosable, "item");
        await ChooseItemAsync(_scripts, trigger, ListOf(trigger), item);
        _scripts.Follow(item);
    }

    /// <summary>The names of the menu's items in order, including those that open a submenu. Give the names that lead to
    /// a submenu, as in <c>Items("Export")</c>, to read its items instead. Reads them whether the menu is open or
    /// not. If a menu with <c>AttachOnFirstUse</c> hasn't been used yet, this points at its trigger first, which draws the
    /// items. Throws for a submenu the menu doesn't have.</summary>
    public IReadOnlyList<string> Items(params string[] submenus) => NamesIn(ListAt(DrawnTrigger(), submenus));

    /// <summary>Whether the checkbox or radio item with this name, through the submenus named before it, is checked.
    /// Reads it whether the menu is open or not. If a menu with <c>AttachOnFirstUse</c> hasn't been used yet, this points
    /// at its trigger first, which draws the items. Throws for a name the menu doesn't have as a checkbox or radio item.</summary>
    public bool IsChecked(params string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Find(ListAt(DrawnTrigger(), path[..^1]), path[^1], "[role=menuitemcheckbox], [role=menuitemradio]",
            "checkbox or radio item").GetAttribute("aria-checked") == "true";
    }

    /// <summary>Whether the item with this name, through the submenus named before it, is disabled. Reads it
    /// whether the menu is open or not. If a menu with <c>AttachOnFirstUse</c> hasn't been used yet, this points at its
    /// trigger first, which draws the items. Throws for a name the menu doesn't have.</summary>
    public bool IsDisabled(params string[] path) => ItemAt(path).GetAttribute("aria-disabled") == "true";

    /// <summary>The <c>Tone</c> of the item with this name, through the submenus named before it, or null for an item
    /// in the menu's own text color. Finds the item as <see cref="IsDisabled"/> does.</summary>
    public Tone? Tone(params string[] path) => Tones.OrNone(ItemAt(path), "tb-menu__item");

    private IElement ItemAt(string[] path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Length, nameof(path));
        return Find(ListAt(DrawnTrigger(), path[..^1]), path[^1],
            AnyItem, "item");
    }

    // The list the trigger opens, or the one reached through these submenus.
    private IElement ListAt(IElement trigger, string[] submenus)
    {
        var list = ListOf(trigger);
        foreach (var name in submenus)
        {
            list = ListOf(Find(list, name, "[data-part=submenu-trigger]", "submenu"));
        }

        return list;
    }

    // The script closes an open menu when an item is chosen, except one that keeps it open.
    internal static Task ChooseItemAsync(ScriptCalls scripts, IElement trigger, IElement menu, IElement item) =>
        menu.HasAttribute("data-open") && !item.HasAttribute("data-keep-open")
            ? scripts.CloseMenuAfterAsync(menu.Id, () => ClickAsync(trigger, item)) : ClickAsync(trigger, item);

    internal static Task ClickAsync(IElement trigger, IElement item)
    {
        if (WayTo(item).FirstOrDefault(step => step.GetAttribute("aria-disabled") == "true") is { } off)
        {
            throw new InvalidOperationException($"The menu item \"{Choices.NameOf(off)}\" is disabled.");
        }

        if (trigger.HasAttribute("data-static") && item.TagName != "A")
        {
            throw new InvalidOperationException(
                "This menu is on a static page, where only its links work; render it on an interactive page.");
        }

        return item.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The item, and those that open the submenus it's in, since what a disabled one holds can't be chosen.
    private static IEnumerable<IElement> WayTo(IElement item)
    {
        yield return item;
        for (var submenu = item.Closest(".tb-submenu"); submenu is not null;
            submenu = submenu.ParentElement?.Closest(".tb-submenu"))
        {
            yield return submenu.QuerySelector("[data-part=submenu-trigger]")!;
        }
    }

    // The script tells the menu it opened or closed.
    private async Task SetOpenAsync(bool open)
    {
        if (IsOpen == open)
        {
            return;
        }

        // Escape still closes a disabled menu that the app opened from code.
        await ToggleAsync(_scripts, open ? EnabledTrigger : Trigger, open);
    }

    internal static async Task ToggleAsync(ScriptCalls scripts, Func<IElement> find, bool open)
    {
        var trigger = await DrawnAsync(find);
        if (trigger.HasAttribute("data-static"))
        {
            throw new InvalidOperationException($"The menu \"{Choices.NameOf(trigger)}\" is on a static page, where it "
                + "opens without its script; render it on an interactive page.");
        }

        var events = scripts.Menu(trigger.GetAttribute("aria-controls"));
        await scripts.InvokeAsync(() => events.OnToggle(open));
    }

    // A menu that attaches on first use has no items until its trigger is pointed at, so this points at it. The trigger
    // is found again after that, since bUnit's elements don't follow a new render.
    internal static async Task<IElement> DrawnAsync(Func<IElement> find)
    {
        var trigger = find();
        if (!Waits(trigger))
        {
            return trigger;
        }

        await trigger.PointerEnterAsync(new PointerEventArgs());
        return find();
    }

    private static bool Waits(IElement trigger) => trigger.HasAttribute("data-attach-on-use");

    private IElement DrawnTrigger() => DrawnAsync(Trigger).GetAwaiter().GetResult();

    private IElement EnabledTrigger()
    {
        var trigger = Trigger();
        return trigger.HasAttribute("disabled") || trigger.GetAttribute("aria-disabled") == "true"
            ? throw new InvalidOperationException($"The menu \"{Choices.NameOf(trigger)}\" is disabled.") : trigger;
    }

    private IElement Trigger() => _trigger();

    private static IElement Named(string name, Func<string, IReadOnlyList<IElement>> findAll)
    {
        var triggers = findAll(Triggers).Where(button => Choices.NameOf(button) == name).ToList();
        return triggers.Count == 1 ? triggers[0] : throw new InvalidOperationException(triggers.Count == 0
            ? $"Expected one menu trigger named \"{name}\", found 0."
            : TrailblazorMarkup.Several(triggers.Count, "menu triggers", name, nameof(TrailblazorMarkup.Menu)));
    }

    private IElement ListOf(IElement opener) =>
        _findAll($"[id='{opener.GetAttribute("aria-controls")}']").SingleOrDefault()
        ?? throw new InvalidOperationException($"The menu that \"{Choices.NameOf(opener)}\" opens isn't in the markup.");

    internal static IReadOnlyList<string> NamesIn(IElement list) => [.. Own(list, AnyItem).Select(Choices.NameOf)];

    // A submenu's items sit inside the parent's list, so only the items whose nearest list is this one count.
    private static IEnumerable<IElement> Own(IElement list, string selector) =>
        list.QuerySelectorAll(selector).Where(item => item.Closest("[role=menu]") == list);

    internal static IElement Find(IElement list, string name, string selector, string kind)
    {
        var found = Own(list, selector).Where(item => Choices.NameOf(item) == name).ToList();
        return found.Count switch
        {
            1 => found[0],
            0 => throw new InvalidOperationException($"The menu has no {kind} named \"{name}\"."),
            _ => throw new InvalidOperationException($"The menu has {found.Count} {kind}s named \"{name}\"."),
        };
    }
}

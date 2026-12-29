using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbDockManager</c>, found by its accessible name, or the only one in the markup. Its panels are
/// named by their titles and its separators by their names, such as "Resize Trails".</summary>
public sealed class TbDockDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbDockDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts) =>
        (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The dock manager, around its dock and the strips at its edges.</summary>
    public IElement Element => _find().ParentElement!;

    /// <summary>The helpers inside the panel with this title, such as
    /// <c>cut.Tb().Dock().Panel("Notes").TextField("Title")</c>, so a field that several panels have can be told
    /// apart. Throws when the panel's content isn't in the markup, as happens until the panel first shows.</summary>
    public TrailblazorMarkup Panel(string panel) =>
        new TrailblazorMarkup(_findAll, _scripts).Within(() => PanelElement(panel));

    /// <summary>The panel with this title, to assert on what it shows. Throws when the panel's content isn't in the
    /// markup, as <see cref="Panel"/> does.</summary>
    public IElement PanelElement(string panel) =>
        PoppedPanels().SingleOrDefault(each => Choices.AriaLabel(each) == panel)
        ?? (Tab(panel).GetAttribute("aria-controls") is { } id
            ? _find().Children.Single(child => child.Id == id)
            : throw new InvalidOperationException($"The content of the panel \"{panel}\" isn't in the markup; select "
                + "the panel first."));

    /// <summary>The titles of every panel's tab, group by group in reading order.</summary>
    public IReadOnlyList<string> Panels => Tabs().Select(Title).ToList();

    /// <summary>The titles of the panels that show, one for each group, each floating window and the auto-hidden
    /// panel that is slid out, in reading order.
    /// While a group fills the dock, its panel shows and each window's.</summary>
    public IReadOnlyList<string> Showing =>
        Tabs().Where(tab => tab.GetAttribute("aria-selected") == "true" && !Covered(tab)).Select(Title).ToList();

    /// <summary>Selects the panel with this title, as clicking its tab does. Throws for a panel behind the group
    /// that fills the dock, as every helper that clicks does, and for one that would cover a panel with
    /// <c>KeepInView</c>. Throws too for one whose tab opens a browser window, which <see cref="ReopenAsync"/> presses.
    /// </summary>
    public async Task SelectAsync(string panel)
    {
        await SlidOutAsync(panel);
        var tab = Reachable(panel);
        ThrowIfKept(tab, panel);
        ThrowIfReopens(tab, panel);
        await tab.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    // The dock disables what would take a panel with KeepInView out of view.
    private static void ThrowIfKept(IElement control, string panel)
    {
        if (control.GetAttribute("aria-disabled") == "true")
        {
            throw new InvalidOperationException(
                $"The dock doesn't allow this for \"{panel}\", since it would take a panel with KeepInView out of view.");
        }
    }

    private static void ThrowIfReopens(IElement control, string panel)
    {
        if (control.HasAttribute("data-pop"))
        {
            throw new InvalidOperationException($"The panel \"{panel}\" opens in a browser window of its own when it is "
                + "pressed: open it with ReopenAsync, or give the dock a layout that doesn't list it in OpensInWindow.");
        }
    }

    /// <summary>Closes the panel with this title, as clicking the close mark on its tab does, so the panel's
    /// <c>CanClose</c> is asked and can keep it open. Throws for a panel that can't be closed.</summary>
    public async Task CloseAsync(string panel)
    {
        await SlidOutAsync(panel);
        await (Reachable(panel).QuerySelector("[data-part=close]")
            ?? throw new InvalidOperationException($"The panel \"{panel}\" can't be closed."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>Moves the tab of the panel with this title along its row by this many places, forward when the
    /// number is positive and back when it's negative, as "Move tab forward" and "Move tab back" in its group's menu
    /// do. The menu acts on the group's showing panel, so each move helper selects the panel first. Throws when the
    /// tab reaches the start or end of its row before it has moved that far.</summary>
    public async Task MoveTabAsync(string panel, int places)
    {
        for (var moved = 0; moved < Math.Abs(places); moved++)
        {
            await ChooseAsync(panel, places > 0 ? "[data-move=forward]" : "[data-move=back]",
                $"The tab of \"{panel}\" is at the {(places > 0 ? "end" : "start")} of its row.");
        }
    }

    /// <summary>Moves the panel with this title to the end of the group with this number, counted from 1 in reading
    /// order, and shows it there, as "Move to group" in its group's menu does. Throws for the panel's own group or a
    /// number the dock doesn't have.</summary>
    public async Task MoveToGroupAsync(string panel, int group) =>
        await ChooseAsync(panel, $"[data-move-group='{group.ToString(CultureInfo.InvariantCulture)}']",
            $"The dock has no other group {group} to move \"{panel}\" to.");

    /// <summary>Gives the panel with this title a new group on this side of its own, sharing the space the group
    /// had, as "New group beside this one" in its group's menu does. Throws for a panel that is alone in its group,
    /// for a compact dock, and for <c>Before</c> or <c>After</c>.</summary>
    public async Task MoveToNewGroupAsync(string panel, DockPosition side) =>
        await ChooseAsync(panel, $"[data-move-beside={Side(side, nameof(side))}]", IsCompact ? Compact
            : $"The panel \"{panel}\" is alone in its group, so it has no group to split.");

    /// <summary>Gives the panel with this title a new group along this edge of the dock, as "New group at the dock's
    /// edge" in its group's menu does. Throws when it's the only panel docked, for a compact dock, and for
    /// <c>Before</c> or <c>After</c>.</summary>
    public async Task MoveToEdgeAsync(string panel, DockPosition edge) =>
        await ChooseAsync(panel, $"[data-move-edge={Side(edge, nameof(edge))}]", IsCompact ? Compact
            : $"The panel \"{panel}\" is the only one docked, so it has nowhere to move.");

    /// <summary>Whether the dock is compact: told that it is narrower than its <c>CompactBelow</c> width, with its
    /// docked panels showing as the tabs of one group in place of the groups its layout puts side by side.</summary>
    public bool IsCompact => _find().HasAttribute("data-compact");

    /// <summary>Whether the dock is <c>Locked</c>, so that its menus offer no moves and its tabs don't drag. For a
    /// locked dock the helpers that move, float, dock, auto-hide or pop out a panel throw; selecting, closing,
    /// maximizing, restoring and resizing still work.</summary>
    public bool IsLocked => _find().HasAttribute("data-locked");

    /// <summary>The title of the dock's <c>ActivePanel</c>, the showing panel of the group that last had the focus or
    /// a press, or null before any has, or while that panel is in a window of its own. bUnit runs no script, so a
    /// press or the focus doesn't change it there; selecting another tab of its group, closing it and the app's own
    /// <c>ActivePanel</c> do.</summary>
    public string? ActivePanel => _find().GetAttribute("data-active-panel") is { } id
        ? Tabs().Concat(StripButtons()).Where(tab => tab.GetAttribute("data-panel") == id).Select(Title)
            .FirstOrDefault()
        : null;

    private const string Locked = "The dock is Locked, so its menus offer no moves: set Locked to false first.";

    /// <summary>Tells the dock that it is narrower than its <c>CompactBelow</c> width or, with false, that it is
    /// wide enough again. On a page the dock's script does this from the dock's own width. A narrow dock whose
    /// layout puts groups side by side becomes compact, unless its <c>CompactBelow</c> is <c>Breakpoint.Xs</c>.
    /// Throws for a dock that shows no tab, since the helper finds the dock's script by one.</summary>
    public async Task NarrowAsync(bool narrow = true)
    {
        var tab = Tabs().FirstOrDefault() ?? throw new InvalidOperationException(
            "The dock shows no tab, and the helper finds the dock's script by one; open a panel first.");
        var report = _scripts.Dock(tab.Id!);
        await _scripts.InvokeAsync(() => report.OnNarrow(narrow, null, false));
    }

    private const string Compact = "The dock is compact: it was told it is narrower than its CompactBelow width and "
        + "shows one group, so a panel can't get a new group. Call NarrowAsync(false), or set a smaller CompactBelow, "
        + "such as Breakpoint.Xs.";

    /// <summary>The titles of the panels in floating windows, window by window, oldest window first.</summary>
    public IReadOnlyList<string> Floating => Tabs().Where(tab => IsWindow(tab.Closest("[data-part=group]")!))
        .Select(Title).ToList();

    /// <summary>The titles of the panels put away on the strips along the dock's edges: the top strip's, then those
    /// of the start, the end and the bottom strips.</summary>
    public IReadOnlyList<string> AutoHidden => StripButtons().Select(Title).ToList();

    /// <summary>Puts the panel with this title away on the strip along this edge of the dock, as "Auto-hide" in its
    /// group's menu does. Throws for a panel that is on that strip already, and for <c>Before</c> or <c>After</c>.
    /// </summary>
    public async Task AutoHideAsync(string panel, DockPosition edge) =>
        await ChooseAsync(panel, $"[data-move-hide={Side(edge, nameof(edge))}]",
            $"The panel \"{panel}\" is on that strip already.");

    /// <summary>Slides the auto-hidden panel with this title out over the dock, as its button on its strip does. A
    /// panel that is out already stays out. Throws for a panel that isn't on a strip, and for one whose button opens a
    /// browser window, which <see cref="ReopenAsync"/> presses.</summary>
    public async Task RevealAsync(string panel)
    {
        var button = StripButtons().SingleOrDefault(each => Title(each) == panel)
            ?? throw new InvalidOperationException($"The panel \"{panel}\" isn't on a strip.");
        if (button.GetAttribute("aria-expanded") != "true")
        {
            ThrowIfKept(button, panel);
            ThrowIfReopens(button, panel);
            await button.ClickAsync(new MouseEventArgs { Detail = 1 });
        }
    }

    /// <summary>Slides the slid-out panel back to its strip, as Escape in it does. Throws when no panel is slid out.
    /// </summary>
    public async Task ConcealAsync()
    {
        var tab = Tabs().FirstOrDefault(each => each.Closest("[data-part=group]")!.HasAttribute("data-edge"))
            ?? throw new InvalidOperationException("No auto-hidden panel is slid out.");
        ThrowIfKept(StripButtons().Single(each => Title(each) == Title(tab)), Title(tab));
        var report = _scripts.Dock(tab.Id!);
        await _scripts.InvokeAsync(() => report.OnConceal(true));
    }

    /// <summary>Takes the panel with this title out into a floating window of its own, as "Float" in its group's
    /// menu does. Throws for a panel that has a window to itself already.</summary>
    public async Task FloatAsync(string panel) =>
        await ChooseAsync(panel, "[data-move=float]", $"The panel \"{panel}\" floats already.");

    /// <summary>Docks the floating panel with this title as the showing tab of the largest group, as "Dock" in its
    /// window's menu does. Throws for a panel that is docked already.</summary>
    public async Task DockAsync(string panel) =>
        await ChooseAsync(panel, "[data-move=dock]", $"The panel \"{panel}\" is docked already.");

    /// <summary>Opens the panel with this title in a browser window of its own, as "Open in new window" in its
    /// group's menu does, and gives the panel. bUnit has no windows, so the panel stays in the markup, drawn as it is
    /// in its window: without a tab, and with its Return button. Throws when the dock's <c>AllowPopOut</c> is off,
    /// or the panel's.</summary>
    public async Task<IElement> PopOutAsync(string panel)
    {
        await ChooseAsync(panel, "[data-move=pop-out]", $"The panel \"{panel}\" can't open in a window of its "
            + "own: the dock's AllowPopOut is off, or the panel's is.");
        return PanelElement(panel);
    }

    /// <summary>The titles of the panels that show in browser windows of their own.</summary>
    public IReadOnlyList<string> PoppedOut => [.. PoppedPanels().Select(panel => Choices.AriaLabel(panel)!)];

    /// <summary>Brings the panel with this title back to the dock from its own browser window, as that window's
    /// Return button does. Throws for a panel that isn't in a window of its own.</summary>
    public async Task ReturnAsync(string panel)
    {
        var button = PoppedPanels().SingleOrDefault(each => Choices.AriaLabel(each) == panel)
            ?.QuerySelector("[data-part=return]")
            ?? throw new InvalidOperationException($"The panel \"{panel}\" isn't in a browser window of its own.");
        await button.ClickAsync(new MouseEventArgs { Detail = 1 });
    }

    /// <summary>The titles of the panels that open in browser windows of their own when they are pressed, as the layout's
    /// <c>OpensInWindow</c> has them in a dock with <c>ReopenWindows</c>: those with tabs, then those on the strips.
    /// </summary>
    public IReadOnlyList<string> OpensInWindow => [.. Tabs().Concat(StripButtons())
        .Where(each => each.HasAttribute("data-pop")).Select(Title)];

    /// <summary>Opens the panel with this title in its browser window again, as a press on its tab, or on its button on
    /// a strip, does, and gives the panel, drawn as for <see cref="PopOutAsync"/>. Throws for a panel that isn't in
    /// <see cref="OpensInWindow"/>.</summary>
    public async Task<IElement> ReopenAsync(string panel)
    {
        // A panel that is slid out opens its window from its tab, as its button slides it back.
        var pressed = StripButtons().SingleOrDefault(each => Title(each) == panel
            && each.GetAttribute("aria-expanded") != "true") ?? Reachable(panel);
        if (!pressed.HasAttribute("data-pop"))
        {
            throw new InvalidOperationException($"The panel \"{panel}\" shows in the dock when it is pressed: the dock's "
                + "ReopenWindows is off, the layout doesn't list the panel in OpensInWindow, the dock is Locked, or the "
                + "dock's AllowPopOut or the panel's is off.");
        }

        await pressed.ClickAsync(new MouseEventArgs { Detail = 1 });
        return PanelElement(panel);
    }

    // The panels drawn as they are in browser windows of their own, where they have no tab to be found by.
    private IEnumerable<IElement> PoppedPanels() =>
        _find().Children.Where(child => child.HasAttribute("data-popped"));

    /// <summary>The box of the floating window that holds the panel with this title, in percent of the dock: where
    /// it starts, from the side where text starts and from the top, and its width and height. Throws for a panel
    /// that isn't in a window.</summary>
    public (double X, double Y, double Width, double Height) Window(string panel)
    {
        var style = WindowRow(panel).GetAttribute("style")!;
        double Number(string name) => double.Parse(
            style.Split($"--_tb-dock-{name}: ")[1].Split(';')[0], CultureInfo.InvariantCulture);
        return (Number("x"), Number("y"), Number("w"), Number("h"));
    }

    /// <summary>Moves the window that holds the panel with this title by this many percent of the dock, to the right
    /// and down when the numbers are positive, as the arrow keys on its Move button do. The window stays inside the
    /// dock. bUnit has no layout, so it takes text to run from left to right. Throws for a panel that isn't in a
    /// window.</summary>
    public async Task MoveWindowAsync(string panel, int right, int down)
    {
        var (x, y, width, height) = Window(panel);
        await ReportWindowAsync(panel, x + right, y + down, width, height, false);
    }

    /// <summary>Resizes the window that holds the panel with this title by this many percent of the dock, wider and
    /// taller when the numbers are positive, as the arrow keys on its grip do. The window stays inside the dock and
    /// keeps a tenth of the dock's width and height; bUnit has no pixels, so <c>MinGroupSize</c> isn't applied.
    /// Throws for a panel that isn't in a window.</summary>
    public async Task ResizeWindowAsync(string panel, int wider, int taller)
    {
        var (x, y, width, height) = Window(panel);
        await ReportWindowAsync(panel, x, y, Math.Clamp(width + wider, 10, 100 - x),
            Math.Clamp(height + taller, 10, 100 - y), true);
    }

    /// <summary>Shows the panel with this title and has its group fill the dock, as "Maximize" in its group's menu
    /// does. Throws when the group is the dock's only one, or fills the dock already.</summary>
    public async Task MaximizeAsync(string panel) => await ChooseAsync(panel, "[data-move=maximize]",
        $"The group of \"{panel}\" is the dock's only one, or fills the dock already.", moves: false);

    /// <summary>Shows every group again, as the Restore button of the group that fills the dock does. Throws when
    /// no group fills the dock.</summary>
    public async Task RestoreAsync() =>
        await (_find().Children.FirstOrDefault(child => child.HasAttribute("data-maximized"))
                ?.QuerySelector("[data-part=restore]")
            ?? throw new InvalidOperationException("No group fills the dock."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Opens the menu of the tab of the panel with this title, as a right-click does, and clicks the item
    /// with this name, through the submenus named before it, as in
    /// <c>ChooseFromTabMenuAsync("Notes", "Move to group", "Group 2: Map")</c>. The menu acts on that panel whether or
    /// not it shows. Throws for an item the menu doesn't have.</summary>
    public async Task ChooseFromTabMenuAsync(string panel, params string[] path)
    {
        await SlidOutAsync(panel);
        await new TbContextMenuDriver(() => Tab(panel).Closest(".tb-context-menu")!, _scripts,
            Reachable(panel).GetAttribute("data-panel")!).ChooseAsync(path);
    }

    /// <summary>The share, in percent, that the part before the separator with this name has of the space it and
    /// the part after it take together. For a slid-out panel's inner edge, which is named like a separator, as in
    /// "Resize Notes", it is the share of the dock the panel takes.</summary>
    public int Size(string separator) =>
        int.Parse(Separator(separator).GetAttribute("aria-valuenow")!, CultureInfo.InvariantCulture);

    /// <summary>Moves the separator with this name, as its keys do, until the part before it has this percent of the
    /// space it and the part after it take together. bUnit has no pixels, so <c>MinGroupSize</c> isn't applied; a
    /// percent below 1 or above 99 throws. For a slid-out panel's inner edge, the percent is the share of the dock the
    /// panel takes, and one below 10 or above 90 throws.</summary>
    public async Task ResizeAsync(string separator, int percent)
    {
        var bar = Separator(separator);
        var slides = bar.GetAttribute("data-part") == "slide-separator";
        var (least, most) = slides ? (10, 90) : (1, 99);
        if (percent < least || percent > most)
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent,
                slides ? "A slid-out panel takes from 10% to 90% of the dock." : "A separator moves from 1% to 99%.");
        }

        // The keys aren't pressed for a separator already there, so nothing is reported.
        if (percent == Size(separator))
        {
            return;
        }

        var report = _scripts.Dock(Tabs().First().Id!);
        var number = int.Parse(_find().GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        if (slides)
        {
            // The edge of the panel that is slid out, whose tab is the one in the row at that edge.
            var panel = Tabs().First(tab => tab.Closest("[data-part=group]")!.HasAttribute("data-edge"))
                .GetAttribute("data-panel")!;
            await _scripts.InvokeAsync(() => report.OnSlide(panel, percent, number));
            return;
        }

        var index = int.Parse(bar.GetAttribute("data-index")!, CultureInfo.InvariantCulture);
        await _scripts.InvokeAsync(() => report.OnResize(index, percent / 100.0, number));
    }

    // Clicks an item of the menu of the panel's group, which acts on the group's showing panel.
    private async Task ChooseAsync(string panel, string item, string missing, bool moves = true)
    {
        if (moves && IsLocked)
        {
            throw new InvalidOperationException(Locked);
        }

        await SlidOutAsync(panel);
        if (Reachable(panel).GetAttribute("aria-selected") != "true")
        {
            await SelectAsync(panel);
        }

        await TbMenuDriver.DrawnAsync(() => HandleMenu.Trigger(Menu()));
        var found = Menu().QuerySelector(item);
        // A showing panel's tab moves unless it's at the end of its row, whatever is kept in view.
        if (found is null || (found.GetAttribute("aria-disabled") == "true"
            && found.GetAttribute("data-move") is "back" or "forward"))
        {
            throw new InvalidOperationException(missing);
        }

        ThrowIfKept(found, panel);
        await found.ClickAsync(new MouseEventArgs { Detail = 1 });

        IElement Menu() => Tab(panel).Closest("[data-part=group]")!.Children
            .SingleOrDefault(child => child.GetAttribute("data-part") == "group-menu")
            ?? throw new InvalidOperationException(IsLocked ? missing
                : "The dock is on a static page, where it has no menus; render it on an interactive page.");
    }

    private static string Side(DockPosition side, string parameter) =>
        side is DockPosition.Before or DockPosition.After
            ? throw new ArgumentOutOfRangeException(parameter, side, "Use Start, End, Top or Bottom.")
            : side.ToString().ToLowerInvariant();

    // The dock's own tabs, not those of tabs inside a panel, by their groups' numbers: bUnit has the rows as they
    // were first rendered, and a window can be older than a docked group.
    private IEnumerable<IElement> Tabs() => _find().Children
        .Where(child => child.GetAttribute("data-part") == "group")
        .OrderBy(group => int.Parse(group.GetAttribute("data-group")!, CultureInfo.InvariantCulture))
        .SelectMany(group => group.QuerySelectorAll("[role=tab]"));

    private IElement Tab(string panel) => Tabs().SingleOrDefault(tab => Title(tab) == panel)
        ?? throw new InvalidOperationException(StripButtons().Any(button => Title(button) == panel)
            ? $"The panel \"{panel}\" is on a strip; slide it out with RevealAsync first."
            : $"No panel is titled \"{panel}\".");

    private IElement WindowRow(string panel) => !StripButtons().Any(button => Title(button) == panel)
        && Tab(panel).Closest("[data-part=group]") is { } row && IsWindow(row) ? row
            : throw new InvalidOperationException($"The panel \"{panel}\" isn't in a floating window.");

    // A slid-out panel is drawn as a window, but it isn't one.
    private static bool IsWindow(IElement row) => row.HasAttribute("data-floating") && !row.HasAttribute("data-edge");

    // The buttons of the strips, which lie beside the dock's area in its frame.
    private IEnumerable<IElement> StripButtons() => _find().ParentElement!.Children
        .Where(child => child.GetAttribute("data-part") == "strip").SelectMany(strip => strip.Children);

    // A panel on a strip has no tab until it slides out, so a helper that needs its tab slides it out first.
    private async Task SlidOutAsync(string panel)
    {
        if (StripButtons().Any(each => Title(each) == panel))
        {
            await RevealAsync(panel);
        }
    }

    // Tells the dock what its script would after a move or a resize of a window.
    private async Task ReportWindowAsync(string panel, double x, double y, double width, double height, bool resized)
    {
        var id = Tab(panel).GetAttribute("data-panel")!;
        var report = _scripts.Dock(Tabs().First().Id!);
        var number = int.Parse(_find().GetAttribute("data-report") ?? "0", CultureInfo.InvariantCulture) + 1;
        await _scripts.InvokeAsync(() => report.OnFloat(id, x, y, width, height, resized, number));
    }

    // On a page, a tab behind the group that fills the dock can't be clicked.
    private IElement Reachable(string panel) => Tab(panel) is var tab && !Covered(tab) ? tab
        : throw new InvalidOperationException(
            $"The panel \"{panel}\" is behind the group that fills the dock; restore the groups first.");

    private static bool Covered(IElement tab) =>
        tab.Closest("[data-part=group]")!.ClassList.Contains("tb-dock__group--covered");

    private IElement Separator(string separator) => _find().Children.SingleOrDefault(child =>
        child.GetAttribute("data-part") is "separator" or "slide-separator"
        && Choices.AriaLabel(child) == separator)
            ?? throw new InvalidOperationException($"No separator is named \"{separator}\".");

    private static string Title(IElement tab) => Choices.NameOf(tab.QuerySelector("[data-part=title]")!);
}

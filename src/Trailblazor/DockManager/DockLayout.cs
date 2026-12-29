using System.Diagnostics.CodeAnalysis;

namespace Trailblazor;

/// <summary>Where each panel of a <see cref="TbDockManager"/> is: a tree of <see cref="DockSplit"/>s and
/// <see cref="DockGroup"/>s, the windows that float above it, the panels put away on the strips along its edges,
/// and the panels the user closed. A layout never changes; each method that changes something returns a new layout.
/// <see cref="ToJson"/> and <see cref="TryParse"/> save and restore one.</summary>
public sealed record DockLayout
{
    /// <summary>Creates a layout. Its tree is tidied as it's taken: a panel listed twice stays where it's first
    /// listed, a group with no panels is dropped, a split with one part gives its place to that part, a split
    /// inside a split of the same direction joins it, and only the first group marked
    /// <see cref="DockGroup.Maximized"/> stays so, and only while the layout has another group for it to cover.
    /// A panel that is docked isn't also in a window, a window left with no panels is dropped, and each window's
    /// box is kept inside the dock. A panel that is docked or in a window isn't also on a strip.</summary>
    /// <param name="root">The docked panels: a group, or a split of groups and other splits. Null docks nothing.
    /// </param>
    /// <param name="closed">The ids of the panels the user closed, which stay hidden until
    /// <see cref="Open"/> shows them again.</param>
    /// <param name="floating">The windows that float above the docked panels, back to front.</param>
    /// <param name="autoHidden">The panels put away on the strips along the dock's edges, in the order their buttons
    /// show.</param>
    /// <param name="revealed">The id of the auto-hidden panel that is slid out over the dock, or null when none is.
    /// </param>
    /// <exception cref="ArgumentException">A window or an auto-hidden panel is null.</exception>
    public DockLayout(DockNode? root = null, IEnumerable<string>? closed = null,
        IEnumerable<DockFloat>? floating = null, IEnumerable<DockAutoHidden>? autoHidden = null,
        string? revealed = null)
    {
        var placed = new HashSet<string>(StringComparer.Ordinal);
        Root = root is null ? null : Tidy(root, placed);
        var alone = Root is DockGroup;
        foreach (var extra in Groups.Where(group => group.Maximized).Skip(alone ? 0 : 1).ToList())
        {
            Root = Swap(Root!, extra, extra with { Maximized = false });
        }

        var windows = new List<DockFloat>();
        foreach (var window in floating ?? [])
        {
            var panels = (window ?? throw new ArgumentException("A layout can't hold a null window.",
                nameof(floating))).Group.Panels.Where(placed.Add).ToList();
            if (panels.Count > 0)
            {
                windows.Add(window.Tidied(panels));
            }
        }

        Floating = windows;
        var strips = new List<DockAutoHidden>();
        foreach (var hidden in autoHidden ?? [])
        {
            if (placed.Add((hidden ?? throw new ArgumentException("A layout can't hold a null auto-hidden panel.",
                nameof(autoHidden))).Panel))
            {
                strips.Add(hidden.Tidied());
            }
        }

        AutoHidden = strips;
        Revealed = strips.Any(hidden => hidden.Panel == revealed) ? revealed : null;
        Closed = [.. (closed ?? []).Distinct().Where(panel => !placed.Contains(panel))];
    }

    /// <summary>The docked panels: a group, or a split of groups and other splits. Null when nothing is docked.
    /// </summary>
    public DockNode? Root { get; }

    /// <summary>The ids of the panels the user closed, oldest first.</summary>
    public IReadOnlyList<string> Closed { get; }

    // What was docked, floating and on the strips before the closed panels closed, for Open to put them back.
    internal DockLayout? Left { get; init => field = value is not null && Closed.Any(value.Holds) ? value : null; }

    /// <summary>The windows that float above the docked panels, back to front.</summary>
    public IReadOnlyList<DockFloat> Floating { get; }

    /// <summary>The panels put away on the strips along the dock's edges, in the order their buttons show.
    /// </summary>
    public IReadOnlyList<DockAutoHidden> AutoHidden { get; }

    /// <summary>The id of the auto-hidden panel that is slid out over the dock, or null when none is.</summary>
    public string? Revealed { get; }

    /// <summary>The ids of the panels that open in browser windows of their own when the user presses their tabs or
    /// buttons, in a dock with <see cref="TbDockManager.ReopenWindows"/>. The dock adds a panel as it goes to its window
    /// and takes it out when the user brings it back, so a saved layout has the panels that were in windows. An app can
    /// list panels here itself, as <c>layout with { OpensInWindow = ["map"] }</c>. A panel listed here, open or closed,
    /// has its place in the layout like any other.</summary>
    public IReadOnlyList<string> OpensInWindow { get; init => field = [.. value.Distinct()]; } = [];

    /// <summary>The docked groups, in reading order.</summary>
    public IEnumerable<DockGroup> Groups => GroupsIn(Root);

    /// <summary>The group that fills the dock and covers the others, or null when every group shows.</summary>
    public DockGroup? Maximized => Groups.FirstOrDefault(group => group.Maximized);

    /// <summary>The group that holds the panel with this id, docked or in a window, or null when the panel is on
    /// a strip, closed or not in the layout.</summary>
    public DockGroup? GroupOf(string panel) => Groups.Concat(Floating.Select(window => window.Group))
        .FirstOrDefault(group => group.Panels.Contains(panel));

    /// <summary>Shows the panel with this id. A docked one becomes the showing tab of its group, and one in a window
    /// the showing tab of its window, which comes to the front. One on a strip slides out over the dock. One
    /// that <see cref="Close"/> closed goes back where it was, or as near as what is left around it allows. Any other
    /// joins the largest group as its showing tab. A group that covers the panel's group is restored. For a panel in a
    /// browser window of its own, only its place in the layout changes: a browser lets a page bring another window
    /// forward only during the user's own click, so that window stays where it is. Show its window, on the panel's
    /// button in the dock, brings it forward.</summary>
    public DockLayout Open(string panel)
    {
        var placed = Holds(panel) ? this : Left?.Holds(panel) is true ? PutBack(panel, Left) : Place(panel);
        if (placed.StripOf(panel) is not null)
        {
            return placed.Revealed == panel ? placed
                : placed.With(placed.Root, placed.Closed, placed.Floating, placed.AutoHidden, panel);
        }

        if (placed.FloatOf(panel) is { } window)
        {
            return placed.InFront(window, window.With(Holding(window.Group, window.Group.Panels, panel)));
        }

        var group = placed.GroupOf(panel)!;
        return (group.Active == panel ? placed : placed.Replace(group, group with { Active = panel })).Uncovered(panel);
    }

    /// <summary>Closes the panel with this id: it leaves its group, its window or its strip and joins
    /// <see cref="Closed"/>, and the layout remembers its place for <see cref="Open"/>. When it was the showing tab,
    /// the tab after it shows instead, or the one before it when it was last. A panel the layout shows nowhere changes
    /// nothing.</summary>
    public DockLayout Close(string panel) => !Holds(panel) ? this
        : TakenOut(panel, Closed.Append(panel)) with { Left = Reopened() };

    /// <summary>Moves the panel with this id beside another panel: to a tab before or after the other's tab, as the
    /// group's showing tab, or to a new group on one side of the other's group, which takes half of that group's
    /// space. A closed panel, a floating one, one on a strip, or one the layout doesn't hold, is docked there. A
    /// target in a window takes the panel as a tab of that window, which comes to the front; a window has no sides,
    /// so a side of one puts the tab after the target's. A target the layout shows nowhere changes nothing. A group
    /// that covers the group the panel ends in is restored.</summary>
    /// <param name="panel">The id of the panel to move.</param>
    /// <param name="target">The id of the panel it goes beside.</param>
    /// <param name="position">Where it goes.</param>
    public DockLayout Move(string panel, string target, DockPosition position)
    {
        if (panel == target || GroupOf(target) is null)
        {
            return this;
        }

        var lifted = Lifted(panel);
        var group = lifted.GroupOf(target)!;
        var at = group.Panels.TakeWhile(each => each != target).Count() + (position == DockPosition.Before ? 0 : 1);
        var joined = Holding(group, [.. group.Panels.Take(at), panel, .. group.Panels.Skip(at)], panel);
        if (lifted.FloatOf(target) is { } window)
        {
            return lifted.InFront(window, window.With(joined));
        }

        return lifted.Replace(group, position is DockPosition.Before or DockPosition.After ? joined
            : Beside(group with { Size = 1 }, panel, position, group.Size)).Uncovered(panel);
    }

    /// <summary>Moves the panel with this id to a new group along an edge of the dock, which takes a quarter of the
    /// dock, or all of it when nothing else is docked. A closed panel, a floating one, one on a strip, or one the
    /// layout doesn't hold, is docked there. A group that filled the dock is restored.</summary>
    /// <param name="panel">The id of the panel to move.</param>
    /// <param name="edge">The edge: Start, End, Top or Bottom.</param>
    /// <exception cref="ArgumentOutOfRangeException">The edge is Before or After, which put a panel beside another
    /// panel.</exception>
    public DockLayout MoveToEdge(string panel, DockPosition edge) => MoveToEdge(panel, edge, 25);

    /// <summary>Moves the panel with this id to a new group along an edge of the dock, which takes this much of the
    /// dock, or all of it when nothing else is docked. A closed panel, a floating one, one on a strip, or one the
    /// layout doesn't hold, is docked there. A group that filled the dock is restored.</summary>
    /// <param name="panel">The id of the panel to move.</param>
    /// <param name="edge">The edge: Start, End, Top or Bottom.</param>
    /// <param name="size">How much of the dock the new group takes, in percent: of its width at the start or end, of
    /// its height at the top or bottom.</param>
    /// <exception cref="ArgumentOutOfRangeException">The edge is Before or After, which put a panel beside another
    /// panel, or the size isn't between 0 and 100.</exception>
    public DockLayout MoveToEdge(string panel, DockPosition edge, double size)
    {
        if (edge is DockPosition.Before or DockPosition.After)
        {
            throw new ArgumentOutOfRangeException(nameof(edge), edge,
                "Before and After put a panel beside another panel; use Move for those.");
        }

        if (size is not (> 0 and < 100))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "A size is a percentage between 0 and 100.");
        }

        var lifted = Lifted(panel);
        return lifted.With(lifted.Root is { } rest
            ? Beside(rest with { Size = (100 - size) / size }, panel, edge, 1) : new DockGroup(panel),
            lifted.Floating).Uncovered(panel);
    }

    /// <summary>Takes the panel with this id out of its group into a window of its own that floats in front of the
    /// others: half as wide and as tall as the dock, over its middle, and a little further down and along for each
    /// window already floating. A closed panel, one on a strip, or one the layout doesn't hold, floats the same way.
    /// </summary>
    public DockLayout Float(string panel)
    {
        // Each new window sits a little down and along from the last, so it doesn't hide the one before it.
        var step = 3 * (Floating.Count % 6);
        return FloatAt(panel, 25 + step, 25 + step, 50, 50);
    }

    /// <summary>Takes the panel with this id out of its group into a window of its own that floats in front of the
    /// others, in this box. A closed panel, one on a strip, or one the layout doesn't hold, floats the same way.
    /// </summary>
    /// <param name="panel">The id of the panel to float.</param>
    /// <param name="x">Where the box starts, in percent of the dock's width, from the side where text starts.</param>
    /// <param name="y">Where the box starts, in percent of the dock's height, from the top.</param>
    /// <param name="width">The box's width, in percent of the dock's.</param>
    /// <param name="height">The box's height, in percent of the dock's.</param>
    public DockLayout FloatAt(string panel, double x, double y, double width, double height)
    {
        var lifted = Lifted(panel);
        return lifted.With(lifted.Root, [.. lifted.Floating, new DockFloat(new DockGroup(panel), x, y, width, height)]);
    }

    /// <summary>Gives the window that holds the panel with this id another box, which the layout keeps inside the
    /// dock. The window keeps its panels and its place among the windows. A panel that isn't in a window changes
    /// nothing.</summary>
    /// <param name="panel">The id of a panel in the window.</param>
    /// <param name="x">Where the box starts, in percent of the dock's width, from the side where text starts.</param>
    /// <param name="y">Where the box starts, in percent of the dock's height, from the top.</param>
    /// <param name="width">The box's width, in percent of the dock's.</param>
    /// <param name="height">The box's height, in percent of the dock's.</param>
    /// <exception cref="ArgumentOutOfRangeException">A number isn't finite.</exception>
    public DockLayout MoveWindow(string panel, double x, double y, double width, double height) =>
        FloatOf(panel) is not { } window ? this : With(Root,
            Floating.Select(each => ReferenceEquals(each, window) ? each.At(x, y, width, height) : each));

    /// <summary>Puts the panel with this id away on the strip along an edge of the dock, after the panels already
    /// there: it leaves its group or its window, and only its title shows until <see cref="Open"/> or the user
    /// slides it out. A closed panel, or one the layout doesn't hold, goes to the strip the same way, and one
    /// already on a strip moves to this edge's and keeps its <see cref="DockAutoHidden.Size"/>.</summary>
    /// <param name="panel">The id of the panel to put away.</param>
    /// <param name="edge">The edge: Start, End, Top or Bottom.</param>
    /// <exception cref="ArgumentOutOfRangeException">The edge is Before or After, which put a panel beside another
    /// panel.</exception>
    public DockLayout AutoHide(string panel, DockPosition edge)
    {
        var hidden = StripOf(panel) is { } was ? new DockAutoHidden(panel, edge) { Size = was.Size }
            : new DockAutoHidden(panel, edge);
        var lifted = Lifted(panel);
        return With(lifted.Root, Closed, lifted.Floating,
            [.. AutoHidden.Where(each => each.Panel != panel), hidden], Revealed == panel ? null : Revealed);
    }

    /// <summary>Gives the auto-hidden panel with this id another size to slide out to, in percent of the dock, which
    /// the layout keeps between 10 and 90. A panel that isn't on a strip changes nothing.</summary>
    /// <param name="panel">The id of the panel on a strip.</param>
    /// <param name="size">How much of the dock it takes when it slides out, as <see cref="DockAutoHidden.Size"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The panel is on a strip and the size isn't a finite number.
    /// </exception>
    public DockLayout ResizeAutoHidden(string panel, double size) => StripOf(panel) is not { } hidden ? this
        : With(Root, Closed, Floating,
            AutoHidden.Select(each => ReferenceEquals(each, hidden) ? each with { Size = size } : each), Revealed);

    /// <summary>Slides the auto-hidden panel that is out over the dock back to its strip, and changes nothing when
    /// none is out.</summary>
    public DockLayout Conceal() => Revealed is null ? this : With(Root, Closed, Floating, AutoHidden, null);

    /// <summary>Shows the panel with this id and has its group fill the dock, covering the other groups, which
    /// keep their places. A panel that isn't docked changes nothing, and in a layout with one group the panel only
    /// shows, since there is nothing to cover.</summary>
    public DockLayout Maximize(string panel)
    {
        if (!Groups.Any(group => group.Panels.Contains(panel)))
        {
            return this;
        }

        var shown = Open(panel);
        var group = shown.GroupOf(panel)!;
        return shown.Replace(group, group with { Maximized = true });
    }

    /// <summary>Shows every group again when one fills the dock, and changes nothing otherwise.</summary>
    public DockLayout Restore() => Maximized is { } group ? Replace(group, group with { Maximized = false }) : this;

    // This layout with a panel back where an earlier layout had it, for a panel that floated only while it showed
    // in a browser window of its own. When nothing else has changed since the panel floated, that is the earlier
    // layout itself.
    internal DockLayout Redocked(string panel, DockLayout before, DockLayout floated) =>
        Same(this, floated with { OpensInWindow = OpensInWindow }) ? before with { OpensInWindow = OpensInWindow }
            : NearWhereItWas(panel, before);

    // The layout with this panel among those that open in windows of their own, or not among them.
    internal DockLayout OpeningInWindow(string panel, bool opens) => OpensInWindow.Contains(panel) == opens ? this
        : this with { OpensInWindow = opens ? [.. OpensInWindow, panel] : [.. OpensInWindow.Where(id => id != panel)] };

    // This layout with a missing panel put back where another layout has it. When nothing that was around it is left,
    // it goes in a window with the same box if it floated, or else at the end of the largest group.
    private DockLayout PutBack(string panel, DockLayout before)
    {
        var back = NearWhereItWas(panel, before);
        return back.Holds(panel) ? back
            : before.FloatOf(panel) is { } window ? FloatAt(panel, window.X, window.Y, window.Width, window.Height)
            : Place(panel);
    }

    // The panel goes to its strip, or after the nearest earlier tab of its old group that is still there, or else
    // before the nearest later one, or, when none is, its group goes back at its size on its side of what was nearest
    // to it. With none of its neighbors left the layout stays as it is.
    private DockLayout NearWhereItWas(string panel, DockLayout before)
    {
        if (before.StripOf(panel) is { } strip)
        {
            var earlier = before.AutoHidden.TakeWhile(hidden => hidden.Panel != panel).Select(hidden => hidden.Panel);
            var strips = AutoHidden.Where(hidden => hidden.Panel != panel).ToList();
            strips.Insert(strips.FindLastIndex(hidden => earlier.Contains(hidden.Panel)) + 1, strip);
            var rest = Lifted(panel);
            return With(rest.Root, Closed, rest.Floating, strips, Revealed);
        }

        if (before.GroupOf(panel) is not { } group)
        {
            return this;
        }

        // A neighbor that has floated since isn't where it was, and may be waiting to go back there itself.
        bool Stays(string other) => GroupOf(other) is not null
            && FloatOf(other) is null == before.FloatOf(other) is null;
        var tabs = group.Panels.ToList();
        var at = tabs.IndexOf(panel);
        foreach (var (tab, side) in tabs.Take(at).Reverse().Select(tab => (tab, DockPosition.After))
            .Concat(tabs.Skip(at + 1).Select(tab => (tab, DockPosition.Before))))
        {
            if (Stays(tab))
            {
                return Move(panel, tab, side);
            }
        }

        foreach (var (part, side) in before.PartsBeside(panel))
        {
            var nearestFirst = side is DockPosition.End or DockPosition.Bottom ? GroupsIn(part).Reverse()
                : GroupsIn(part);
            var left = nearestFirst.SelectMany(each => each.Panels).Where(Stays).ToList();
            if (left.Count == 0)
            {
                continue;
            }

            // The part as it is now, when the tree still has one that holds just what is left of it. The group
            // then shares that part's space with it as the two shared it before.
            var lifted = Lifted(panel);
            if (NodesIn(lifted.Root).FirstOrDefault(node =>
                left.ToHashSet().SetEquals(GroupsIn(node).SelectMany(each => each.Panels))) is not { } now)
            {
                return Move(panel, left[0], side);
            }

            var (own, kept) = (new DockGroup(panel) { Size = group.Size }, now with { Size = part.Size });
            var vertical = side is DockPosition.Top or DockPosition.Bottom;
            // A split of the same direction as the one around the part joins it, its parts sharing its size, so it
            // is sized for the part to keep the space it has now.
            var joins = NodesIn(lifted.Root).OfType<DockSplit>().Any(split => split.Vertical == vertical
                && split.Children.Any(child => ReferenceEquals(child, now)));
            return lifted.Replace(now,
                new DockSplit(side is DockPosition.Start or DockPosition.Top ? [own, kept] : [kept, own])
                {
                    Vertical = vertical,
                    Size = joins ? now.Size * (part.Size + group.Size) / part.Size : now.Size,
                }).Uncovered(panel);
        }

        return this;
    }

    // The parts of the tree on either side of this panel's group, each with the side of it that the group is on:
    // first those in its own split, nearest first, then those next to that split in the one around it, and so on
    // outward.
    private IEnumerable<(DockNode Part, DockPosition Side)> PartsBeside(string panel)
    {
        foreach (var split in NodesIn(Root).OfType<DockSplit>().Reverse())
        {
            var at = split.Children.ToList()
                .FindIndex(child => GroupsIn(child).Any(group => group.Panels.Contains(panel)));
            for (var away = 1; at >= 0 && away < split.Children.Count; away++)
            {
                if (at - away >= 0)
                {
                    yield return (split.Children[at - away], split.Vertical ? DockPosition.Bottom : DockPosition.End);
                }

                if (at + away < split.Children.Count)
                {
                    yield return (split.Children[at + away], split.Vertical ? DockPosition.Top : DockPosition.Start);
                }
            }
        }
    }

    // Every node of a tree, each before what it holds.
    private static IEnumerable<DockNode> NodesIn(DockNode? node) => node is null ? []
        : node is DockSplit split ? split.Children.SelectMany(NodesIn).Prepend(node) : [node];

    /// <summary>The layout with only these panels: any other id leaves its group, its window or its strip as
    /// <see cref="Close"/> would take it out, and leaves <see cref="Closed"/> too, so the layout doesn't remember
    /// it. Use it on a saved layout to drop the panels a newer version of the app no longer has, since a layout
    /// otherwise keeps a place for every id it ever held.</summary>
    /// <param name="panels">The ids to keep, which are usually all the panels the app has now.</param>
    public DockLayout Retain(IEnumerable<string> panels)
    {
        var kept = panels.ToHashSet(StringComparer.Ordinal);
        DockLayout Kept(DockLayout layout) => layout.PanelIds.Where(panel => !kept.Contains(panel)).ToList()
            .Aggregate(layout, (current, panel) => current.TakenOut(panel, current.Closed));
        var layout = Kept(this);
        return layout.With(layout.Root, layout.Closed.Where(kept.Contains), layout.Floating, layout.AutoHidden,
            layout.Revealed) with
        {
            Left = Left is null ? null : Kept(Left),
            OpensInWindow = [.. OpensInWindow.Where(kept.Contains)],
        };
    }

    /// <summary>The layout with the panels that only the other layout knows: each is docked, floats or is on a strip
    /// as the other layout has it, or as near as what is left around it allows, or is closed when it is closed there.
    /// Those that the other layout lists in <see cref="OpensInWindow"/> are listed here too. The tabs that show here
    /// keep showing. Use it on a saved layout to add the panels that a newer version of the app starts with, which
    /// otherwise join the largest group.</summary>
    /// <param name="other">The layout to take the panels from, which is usually the one the app starts with.</param>
    public DockLayout WithPanelsFrom(DockLayout other)
    {
        var layout = this with
        {
            OpensInWindow = [.. OpensInWindow,
                .. other.OpensInWindow.Where(panel => !Holds(panel) && !Closed.Contains(panel))],
        };
        foreach (var panel in other.PanelIds.Where(panel => !Holds(panel) && !Closed.Contains(panel)))
        {
            layout = layout.PutBack(panel, other);
        }

        layout = layout.Showing(other).Showing(this);
        var closed = other.Closed.Where(panel => !Holds(panel) && !Closed.Contains(panel)).ToList();
        if (closed.Count > 0)
        {
            var left = closed.Where(panel => other.Left?.Holds(panel) is true)
                .Aggregate(layout.Reopened(), (all, panel) => all.PutBack(panel, other.Left!));
            layout = layout.With(layout.Root, layout.Closed.Concat(closed), layout.Floating, layout.AutoHidden,
                Revealed) with { Left = left };
        }

        return Maximized is { Active: { } front } ? layout.Maximize(front) : layout;
    }

    // The layout with the tabs that show in another layout showing here too.
    private DockLayout Showing(DockLayout other)
    {
        var fronts = other.Groups.Concat(other.Floating.Select(window => window.Group))
            .Select(group => group.Active!).ToHashSet();
        DockGroup Shown(DockGroup group) =>
            group with { Active = group.Panels.FirstOrDefault(fronts.Contains) ?? group.Active };
        var root = Groups.ToList().Aggregate(Root, (tree, group) => Swap(tree!, group, Shown(group)));
        return With(root, Floating.Select(window => window.With(Shown(window.Group))));
    }

    private IEnumerable<string> PanelIds => Groups.Concat(Floating.Select(window => window.Group))
        .SelectMany(group => group.Panels).Concat(AutoHidden.Select(hidden => hidden.Panel));

    // The places of the panels that show, and of the closed ones as if they had stayed, so panels that close one after
    // another and come back in any order find each other.
    private DockLayout Reopened()
    {
        var all = Closed.Where(panel => Left?.Holds(panel) is true).Reverse().Aggregate(this,
            (layout, panel) => layout.PutBack(panel, Left!));
        return new(all.Root, null, all.Floating, all.AutoHidden);
    }

    internal bool Holds(string panel) => GroupOf(panel) is not null || StripOf(panel) is not null;

    /// <summary>Writes the layout as JSON, which <see cref="TryParse"/> reads back.</summary>
    public string ToJson() => DockLayoutJson.Write(this);

    /// <summary>Reads a layout that <see cref="ToJson"/> wrote, giving false for text that isn't one.</summary>
    /// <param name="json">The JSON. Text saved by an app can be stale or damaged, so anything that isn't a layout
    /// gives false instead of throwing.</param>
    /// <param name="layout">The layout, when the JSON holds one.</param>
    public static bool TryParse([NotNullWhen(true)] string? json, [NotNullWhen(true)] out DockLayout? layout) =>
        (layout = DockLayoutJson.Read(json)) is not null;

    /// <summary>Whether the other layout has an equal tree, equal windows in the same order, the same closed
    /// panels in the same order, equal strips, the same panel slid out and the same panels in
    /// <see cref="OpensInWindow"/>.</summary>
    public bool Equals(DockLayout? other) => other is not null && Equals(Root, other.Root)
        && Closed.SequenceEqual(other.Closed) && Floating.SequenceEqual(other.Floating)
        && AutoHidden.SequenceEqual(other.AutoHidden) && Revealed == other.Revealed
        && OpensInWindow.SequenceEqual(other.OpensInWindow);

    // Equal layouts can still differ in where their closed panels were.
    internal static bool Same(DockLayout? one, DockLayout? other) =>
        Equals(one, other) && Equals(one?.Left, other?.Left);

    /// <summary>A hash that equal layouts share.</summary>
    public override int GetHashCode() => HashCode.Combine(Root, Closed.Count);

    // The layout with the panel in it: where it is, or else at the end of the largest group, without showing it.
    internal DockLayout Place(string panel)
    {
        if (Holds(panel))
        {
            return this;
        }

        var largest = Arrange(_ => true).Groups.MaxBy(box => box.Box.Width * box.Box.Height)?.Group;
        return largest is null ? With(new DockGroup(panel), Floating)
            : Replace(largest, Holding(largest, [.. largest.Panels, panel], largest.Active));
    }

    // The layout with the window of a floating panel in front of the others.
    internal DockLayout Raise(string panel) => FloatOf(panel) is { } window ? InFront(window, window) : this;

    // The layout with one separator moved: the parts on its two sides share their combined size anew, the one
    // before taking the given fraction of it.
    internal DockLayout Resize(DockSplit split, int before, int after, double fraction)
    {
        var total = split.Children[before].Size + split.Children[after].Size;
        var children = split.Children.ToArray();
        children[before] = children[before] with { Size = total * fraction };
        children[after] = children[after] with { Size = total * (1 - fraction) };
        return Replace(split, new DockSplit(children) { Vertical = split.Vertical, Size = split.Size });
    }

    // Boxes for the groups that show a panel and for the separators between them, in reading order. A part with no
    // panel to show leaves its space to its siblings.
    internal DockArrangement Arrange(Func<string, bool> shows)
    {
        var groups = new List<DockGroupBox>();
        var separators = new List<DockSeparatorBox>();
        if (Root is not null && Shows(Root, shows))
        {
            Arrange(Root, new DockBox(0, 0, 100, 100), shows, groups, separators);
        }

        // A group has nothing to cover when it's the only one that shows.
        var maximized = groups.Count > 1 ? groups.FindIndex(box => box.Group.Maximized) : -1;
        var floats = new List<DockGroupBox>();
        foreach (var window in Floating)
        {
            var panels = window.Group.Panels.Where(shows).ToList();
            if (panels.Count > 0)
            {
                floats.Add(new DockGroupBox(window.Group, new DockBox(window.X, window.Y, window.Width, window.Height),
                    panels, shows(window.Group.Active!) ? window.Group.Active! : panels[0]));
            }
        }

        // The slid-out panel is drawn as a window with one tab, across its edge of the dock.
        var strips = AutoHidden.Where(hidden => shows(hidden.Panel)).ToList();
        var revealed = strips.FirstOrDefault(hidden => hidden.Panel == Revealed) is { } slid
            ? new DockGroupBox(new DockGroup(slid.Panel), slid.Box, [slid.Panel], slid.Panel) : null;
        return new DockArrangement(groups, separators, maximized < 0 ? null : maximized, floats, strips, revealed);
    }

    // The place on a strip of an auto-hidden panel.
    internal DockAutoHidden? StripOf(string panel) => AutoHidden.FirstOrDefault(hidden => hidden.Panel == panel);

    // The layout with another tree and other windows, and everything else as it is. A panel that the tree or a window
    // now holds leaves its strip as the layout is tidied.
    private DockLayout With(DockNode? root, IEnumerable<DockFloat> floating) =>
        With(root, Closed, floating, AutoHidden, Revealed);

    private DockLayout With(DockNode? root, IEnumerable<string> closed, IEnumerable<DockFloat> floating,
        IEnumerable<DockAutoHidden> autoHidden, string? revealed) =>
        new(root, closed, floating, autoHidden, revealed) { Left = Left, OpensInWindow = OpensInWindow };

    private DockLayout Replace(DockNode node, DockNode replacement) => With(Swap(Root!, node, replacement), Floating);

    // The window that holds a panel.
    internal DockFloat? FloatOf(string panel) => Floating.FirstOrDefault(window => window.Group.Panels.Contains(panel));

    // The layout with a window, as it is or changed, in front of the others.
    private DockLayout InFront(DockFloat window, DockFloat changed) => ReferenceEquals(Floating[^1], window)
        && window.Equals(changed) ? this
        : With(Root, [.. Floating.Where(each => !ReferenceEquals(each, window)), changed]);

    // The layout with the panel out of its group or window, for the caller to place again.
    private DockLayout Lifted(string panel) => With(Without(panel), FloatingWithout(panel));

    // The layout with the panel out of its group, its window or its strip.
    private DockLayout TakenOut(string panel, IEnumerable<string> closed) => With(Without(panel), closed,
        FloatingWithout(panel), AutoHidden.Where(hidden => hidden.Panel != panel), Revealed);

    // The windows with the panel out of the one that holds it. A window left empty goes when the layout is tidied.
    private IEnumerable<DockFloat> FloatingWithout(string panel) => Floating.Select(window =>
        window.Group.Panels.Contains(panel) ? window.With(Without(window.Group, panel)) : window);

    // The layout with nothing covering the group of a docked panel that was just shown.
    private DockLayout Uncovered(string panel) =>
        Maximized is { } group && !group.Panels.Contains(panel) ? Restore() : this;

    // A group with other panels, in the place of this one.
    private static DockGroup Holding(DockGroup group, IEnumerable<string> panels, string? active) =>
        new(panels) { Active = active, Size = group.Size, Maximized = group.Maximized };

    // The tree with the panel out of its group. A group left empty goes when the tree is tidied.
    private DockNode? Without(string panel) =>
        Groups.FirstOrDefault(each => each.Panels.Contains(panel)) is { } group
            ? Swap(Root!, group, Without(group, panel)) : Root;

    // A group with one panel out of it, where the tab after it shows in its place, or the one before it when it was
    // last.
    private static DockGroup Without(DockGroup group, string panel)
    {
        var left = group.Panels.Where(each => each != panel).ToList();
        var index = group.Panels.TakeWhile(each => each != panel).Count();
        var active = group.Active == panel ? left.ElementAtOrDefault(Math.Min(index, left.Count - 1)) : group.Active;
        return Holding(group, left, active);
    }

    // A split of a part and a new group for the panel on one side of it.
    private static DockSplit Beside(DockNode part, string panel, DockPosition position, double size)
    {
        var own = new DockGroup(panel);
        return new DockSplit(position is DockPosition.Start or DockPosition.Top ? [own, part] : [part, own])
        {
            Vertical = position is DockPosition.Top or DockPosition.Bottom,
            Size = size,
        };
    }

    private static void Arrange(DockNode node, DockBox box, Func<string, bool> shows, List<DockGroupBox> groups,
        List<DockSeparatorBox> separators)
    {
        if (node is DockGroup group)
        {
            var panels = group.Panels.Where(shows).ToList();
            groups.Add(new DockGroupBox(group, box, panels, shows(group.Active!) ? group.Active! : panels[0]));
            return;
        }

        var split = (DockSplit)node;
        var shown = Enumerable.Range(0, split.Children.Count).Where(index => Shows(split.Children[index], shows))
            .ToList();
        var total = shown.Sum(index => split.Children[index].Size);
        var start = split.Vertical ? box.Y : box.X;
        (int Index, DockBox Box)? last = null;
        foreach (var index in shown)
        {
            var length = (split.Vertical ? box.Height : box.Width) * split.Children[index].Size / total;
            var child = split.Vertical ? box with { Y = start, Height = length }
                : box with { X = start, Width = length };
            if (last is { } before)
            {
                separators.Add(new DockSeparatorBox(split, before.Index, index, before.Box, child));
            }

            Arrange(split.Children[index], child, shows, groups, separators);
            last = (index, child);
            start += length;
        }
    }

    private static bool Shows(DockNode node, Func<string, bool> shows) =>
        GroupsIn(node).Any(group => group.Panels.Any(shows));

    private static IEnumerable<DockGroup> GroupsIn(DockNode? node) => node switch
    {
        DockGroup group => [group],
        DockSplit split => split.Children.SelectMany(GroupsIn),
        _ => [],
    };

    // The tree with one node, found by reference, replaced.
    private static DockNode Swap(DockNode node, DockNode target, DockNode replacement) =>
        ReferenceEquals(node, target) ? replacement
        : node is DockSplit split ? new DockSplit(split.Children.Select(child => Swap(child, target, replacement)))
            { Vertical = split.Vertical, Size = split.Size }
        : node;

    private static DockNode? Tidy(DockNode node, HashSet<string> docked)
    {
        if (node is DockGroup group)
        {
            var panels = group.Panels.Where(docked.Add).ToList();
            return panels.Count == 0 ? null
                : panels.Count == group.Panels.Count ? group
                : Holding(group, panels, group.Active);
        }

        var split = (DockSplit)node;
        var children = new List<DockNode>();
        foreach (var child in split.Children.Select(child => Tidy(child, docked)).OfType<DockNode>())
        {
            // A split of the same direction joins this one, its parts sharing the size it had.
            if (child is DockSplit inner && inner.Vertical == split.Vertical)
            {
                var total = inner.Children.Sum(each => each.Size);
                children.AddRange(inner.Children.Select(each => each with { Size = child.Size * each.Size / total }));
            }
            else
            {
                children.Add(child);
            }
        }

        return children.Count switch
        {
            0 => null,
            1 => children[0] with { Size = split.Size },
            _ => children.SequenceEqual(split.Children, ReferenceEqualityComparer.Instance) ? split
                : new DockSplit(children) { Vertical = split.Vertical, Size = split.Size },
        };
    }
}

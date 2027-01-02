using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>Shows items as a tree that expands and collapses, with selection, checkboxes, a filter, children that
/// load when opened, and the full keyboard of a WAI-ARIA tree. Give it your own items, usually a
/// <see cref="KeySelector"/>, and either a <see cref="ChildrenSelector"/> or a <see cref="ParentKeySelector"/>; or
/// write its rows as nested <see cref="TbTreeItem{TItem}"/>s. <typeparamref name="TKey"/> is the type of its keys,
/// which <see cref="KeySelector"/> gives; a tree whose items are their own keys must name it, as with
/// <c>TKey="string"</c>.</summary>
[CascadingTypeParameter(nameof(TItem))]
public partial class TbTreeView<TItem, TKey> : IAsyncDisposable, ITreeItemHost<TItem> where TKey : notnull
{
    // The chevron is the same on every row, so it's markup rather than a component each row draws.
    private static readonly MarkupString Chevron = new($"<svg viewBox=\"{BuiltInIcons.ChevronEnd.ViewBox}\" "
        + "fill=\"currentColor\" aria-hidden=\"true\" class=\"" + ClassNames.Join("tb-icon",
            ClassNames.Modifier("tb-icon", Size.Small), BuiltInIcons.ChevronEnd.MirrorsInRightToLeft
                ? "tb-icon--mirrored" : null, "tb-tree__chevron") + $"\">{BuiltInIcons.ChevronEnd.Svg}</svg>");

    private readonly List<TbTreeItem<TItem>> _declaredRoots = [];
    private readonly Dictionary<object, TbTreeItem<TItem>> _declared = [];
    private readonly Dictionary<object, TreeNode<TItem>> _nodes = [];
    private readonly Dictionary<string, TreeNode<TItem>> _byId = [];
    private readonly Dictionary<object, List<TItem>> _loaded = [];
    private readonly Dictionary<object, (CancellationTokenSource Cancel, TaskCompletionSource Done)> _loads = [];
    private readonly HashSet<object> _failed = [];

    // The rows whose children the tree has asked LoadChildren for, whatever came of it.
    private readonly HashSet<object> _asked = [];
    private readonly Dictionary<object, bool?> _checkStates = [];
    private readonly Dictionary<object, ElementReference> _rowRefs = [];
    // What a TbTreeItemEnd in a row's template shows at the row's end, by the row's key.
    private readonly Dictionary<object, ContentSlot> _endSlots = [];
    // Set once a TbTreeItemEnd fills a row's end; from then on every row draws its end through a TreeRowEnd.
    private bool _slottedEnds;
    private readonly Dictionary<object, int> _rowIndex = [];
    // Kept across rebuilds, so a row keeps its id and the focus held by that id.
    private readonly KeyIds _ids = new();
    // Rows the filter opened that the user closed; they open again when the filter finds other rows.
    private readonly HashSet<object> _closedWhileFiltering = [];
    private List<TreeNode<TItem>> _roots = [];
    private List<TreeRow<TItem>> _rows = [];
    private int[] _inside = [];
    private int _rowsVersion;
    private HashSet<object> _keep = [];
    private HashSet<object> _matches = [];
    private HashSet<object> _matchAncestors = [];
    private HashSet<object> _expanded = [];
    private HashSet<object> _selected = [];
    private HashSet<object> _checked = [];
    private IReadOnlyCollection<TKey>? _expandedFromParent;
    private IReadOnlyCollection<TKey>? _selectedFromParent;
    private TKey? _selectedKeyFromParent;
    private IReadOnlyCollection<TKey>? _checkedFromParent;
    private object? _anchor;
    private string? _focusId;
    // The row the browser last said has focus, which a virtualized tree keeps rendered until focus has moved on.
    private string? _browserFocusId;
    // The scroll still moving focus, if any: until it's done, the browser's word about a row it passes doesn't undo it.
    private TaskCompletionSource? _focusing;
    private bool _initialExpandDone;
    private bool _itemsChanged;
    private bool _itemsRegistered;
    private (object Key, bool Focus, TaskCompletionSource Done)? _scrollAfterRender;
    // The scroll the last render drew its row for; one asked for after that render waits for the next.
    private TaskCompletionSource? _scrollRendered;
    // The scrolls still running, whose rows a virtualized tree keeps rendered until they end.
    private readonly List<(object Key, bool Focus, TaskCompletionSource Done)> _scrolls = [];
    // With Virtualize, the rows the browser last said were in view; until it says, the first ones render.
    private readonly ShownWindow _window = new();
    private ElementReference _tree;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<TreeViewEvents>? _events;
    private bool _disposed;
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _rowClick;
    private readonly ItemHandlers<object, Func<Task>> _rowDoubleClick;
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _toggle;
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _toggleCheck;
    private ControlTelemetry? _telemetry;
    private object? _builtFor;
    private object? _rowsFor;
    private object? _flattenedFor;
    private Func<TItem, bool>? _flattenedFilter;
    private TreeScope<TItem>? _scope;
    private int _version;
    // Set by ExpandAllAsync, so declared rows that appear as their parents open are opened too, until a row is closed.
    private int? _expandAllDepth;
    // Set by ExpandAllAsync until a render opens no more rows and adds none, so the tree stays busy in between.
    private bool _expandingAll;
    // The open rows before the parent gave new ExpandedKeys, so the declared rows that changed can raise
    // ExpandedChanged.
    private HashSet<object>? _expandedByParent;

    // The user's clicks, toggles and drops whose handlers have finished, shown as data-commits.
    private int _commits;
    // The row whose text is a rename box, or null.
    private TreeRenaming? _rename;
    private MenuMoves? _menuMoves;
    // Set while OnRename runs, so a second Enter, or focus leaving the box, doesn't ask again.
    private bool _savingRename;

    /// <summary>Creates the tree view.</summary>
    public TbTreeView()
    {
        _rowClick = new(key => args => CountedAsync(() => OnNodeAsync(key, node => OnRowClickAsync(node, args))),
            byValue: true);
        _rowDoubleClick = new(key => () => CountedAsync(() => OnNodeAsync(key, OnRowDoubleClickAsync)), byValue: true);
        _toggle = new(key => args => CountedAsync(() => OnNodeAsync(key,
            node => ToggleAsync(node, ControlTelemetry.InputOf(args)))), byValue: true);
        _toggleCheck = new(key => args => CountedAsync(() => OnNodeAsync(key,
            node => ToggleCheckAsync(node, ControlTelemetry.InputOf(args)))), byValue: true);
    }

    /// <summary>The roots, or with a <see cref="ParentKeySelector"/>, every item. The rows are built again when this
    /// is a new collection; call <see cref="RefreshAsync"/> after changing it, or the children it holds, in place.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem> Items { get; set; } = [];

    [CascadingParameter]
    private ITreeChoice? Choice { get; set; }

    /// <summary>The rows as nested <see cref="TbTreeItem{TItem}"/>s, in place of <see cref="Items"/>. Other content
    /// written among them shows where it is written.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Gives each item a key that stays the same across renders, such as its id. Expansion, selection,
    /// checks and focus follow keys, so they survive when <see cref="Items"/> is replaced with new instances.
    /// Defaults to the item itself when <typeparamref name="TKey"/> is the item's type, which suits strings and
    /// records whose members all compare by value. A row's
    /// <c>data-key</c> is the key's text when it is a string, number, date or other formattable value, and a made-up id
    /// such as <c>key-3</c> otherwise, or when that text is empty or another key already has it.</summary>
    [Parameter]
    public Func<TItem, TKey>? KeySelector { get; set; }

    /// <summary>Gives an item's children, for items that hold their own. Call <see cref="RefreshAsync"/> when what it
    /// reads from outside the item changes.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<TItem>?>? ChildrenSelector { get; set; }

    /// <summary>Gives an item's parent key, or null for a root, for a flat list of every item. Children keep the
    /// list's order.</summary>
    [Parameter]
    public Func<TItem, object?>? ParentKeySelector { get; set; }

    /// <summary>Loads an item's children the first time it is opened. The token is canceled if the item is closed
    /// first. The children stay loaded for as long as the tree is on the page, and <see cref="ReloadChildrenAsync"/>
    /// loads them again. One that turns up in <see cref="Items"/> or under another item moves there. A load fails when
    /// two of the children have the same key, or one has the key of an item above it or of one the app gave the tree.
    /// </summary>
    [Parameter]
    public Func<TItem, CancellationToken, Task<IEnumerable<TItem>>>? LoadChildren { get; set; }

    /// <summary>Whether an item is a parent, so its row has a toggle while it has no children: before
    /// <see cref="LoadChildren"/> loads them, or when <see cref="ChildrenSelector"/> or <see cref="ParentKeySelector"/>
    /// gives it none, such as an empty folder. An empty parent opens with nothing inside, and its
    /// <see cref="InsertTemplate"/> slot adds its first child. A row whose children load empty is a leaf, and a row
    /// with children is always a parent. When null and <see cref="LoadChildren"/> is set, every item is a parent until
    /// its children load; otherwise only items with children are.</summary>
    [Parameter]
    public Func<TItem, bool>? HasChildren { get; set; }

    /// <summary>The text of an item's row, and what typing a letter finds. Defaults to the item's own text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemText { get; set; }

    /// <summary>An icon before an item's text.</summary>
    [Parameter]
    public Func<TItem, Icon?>? ItemIcon { get; set; }

    /// <summary>CSS classes for an item's row, such as one that marks rows needing attention.</summary>
    [Parameter]
    public Func<TItem, string?>? ItemClass { get; set; }

    /// <summary>Extra attributes for an item's row, such as an <c>id</c> a test finds the row by. Any attribute the
    /// tree sets itself wins, such as its role, ARIA attributes, <c>data-*</c> hooks, <c>tabindex</c>, <c>style</c>
    /// and <c>class</c>; use <see cref="ItemClass"/> to add classes. The exception is <c>data-context-key</c>: set it to
    /// give a context menu around the tree a key of your own for the row. On a <see cref="TbTreeItem{TItem}"/> with a
    /// value, the item's own attributes win over these. A row's toggle is its <c>[data-part="toggle"]</c> child, so a
    /// row given the id <c>trail-12</c> has its toggle at <c>#trail-12 > [data-part="toggle"]</c>.</summary>
    [Parameter]
    public Func<TItem, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    /// <summary>Extra CSS classes for the tree's inner parts.</summary>
    [Parameter]
    public TreeViewClasses? Classes { get; set; }

    /// <summary>Draws a row's content instead of its icon and text. Put the text in an element with
    /// <c>data-part="text"</c> to keep the row's ellipsis and the heavier weight of a filter's match. The template
    /// can put that element in wrappers of its own, however deep; make a wrapper a flex container when it holds
    /// other content beside the text.</summary>
    [Parameter]
    public RenderFragment<TreeItemContext<TItem, TKey>>? ItemTemplate { get; set; }

    /// <summary>Content at the end of a row, such as badges or action buttons. Clicks and keys in it never select,
    /// expand or activate the row.</summary>
    [Parameter]
    public RenderFragment<TreeItemContext<TItem, TKey>>? ItemEndTemplate { get; set; }

    /// <summary>A value from the page that a template, or a function such as <see cref="ItemClass"/>, reads, such as
    /// <c>_canRename</c>. Rows don't draw again just because the parent renders; when this value changes, compared
    /// with <c>Equals</c>, every row draws again, as <see cref="RenderRows"/> does.</summary>
    [Parameter]
    public object? RowsVersion { get; set; }

    /// <summary>Gives an item's version, a value that changes whenever anything its row shows changes, such as
    /// <c>item => item.UpdatedAt</c>. With it, new <see cref="Items"/>, <see cref="RefreshAsync"/>, a move or a rename
    /// draws again only the rows whose version, state or place changed, rather than every row, so a long tree that
    /// changes often stays quick. Versions are compared with <c>Equals</c> each time the tree renders, and the items
    /// themselves aren't compared: a row that isn't drawn again keeps the item its templates were last given. A tree
    /// with both an <see cref="InsertTemplate"/> and a <see cref="Filter"/> still draws every row again.</summary>
    [Parameter]
    public Func<TItem, object?>? RowVersion { get; set; }

    /// <summary>The keys of the open rows. Bind it with <c>@bind-ExpandedKeys</c> to open rows from code or to save
    /// them. A <see cref="TbTreeItem{TItem}"/> with no value has no key, so it opens and closes only by the user,
    /// <see cref="ExpandAllAsync"/> and <see cref="CollapseAllAsync"/>, or as a row inside it is opened.</summary>
    [Parameter]
    public IReadOnlyCollection<TKey>? ExpandedKeys { get; set; }

    /// <summary>Raised when rows open or close.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TKey>> ExpandedKeysChanged { get; set; }

    /// <summary>How many levels open on the first render, when <see cref="ExpandedKeys"/> isn't given. Defaults to
    /// 0.</summary>
    [Parameter]
    public int InitialExpandDepth { get; set; }

    /// <summary>How many rows can be selected. Defaults to <see cref="SelectionMode.Single"/>, since a tree usually
    /// selects one row, as in the WAI-ARIA tree pattern; a data grid defaults to none.</summary>
    [Parameter]
    public SelectionMode SelectionMode { get; set; } = SelectionMode.Single;

    /// <summary>Selects each row the keys move focus to, with the arrows, Home, End or typing, so the selection is
    /// always the focused row, as in a list of files with a preview beside it. Ctrl or Cmd with a key moves focus
    /// alone. Applies to <see cref="SelectionMode.Single"/>.</summary>
    [Parameter]
    public bool SelectionFollowsFocus { get; set; }

    /// <summary>Whether typing a row's first letters moves focus to it. Defaults to true; turn it off when the page has
    /// single-letter shortcuts that should still work while the tree has focus.</summary>
    [Parameter]
    public bool TypeAhead { get; set; } = true;

    /// <summary>The keys of the selected rows. Bind it with <c>@bind-SelectedKeys</c>, or a
    /// <see cref="SelectionMode.Single"/> tree's one key with <c>@bind-SelectedKey</c>.</summary>
    [Parameter]
    public IReadOnlyCollection<TKey>? SelectedKeys { get; set; }

    /// <summary>Raised when the selection changes.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TKey>> SelectedKeysChanged { get; set; }

    /// <summary>The key of the selected row of a <see cref="SelectionMode.Single"/> tree. Bind it with
    /// <c>@bind-SelectedKey</c>. The key type's default, such as null for a string or 0 for an <c>int</c>, means no row
    /// is selected, so a tree with a row whose key is 0 binds <see cref="SelectedKeys"/> instead.</summary>
    [Parameter]
    public TKey? SelectedKey { get; set; }

    /// <summary>Raised when the selected row of a <see cref="SelectionMode.Single"/> tree changes, with the key type's
    /// default once none is selected.</summary>
    [Parameter]
    public EventCallback<TKey?> SelectedKeyChanged { get; set; }

    /// <summary>Raised when a row is activated with Enter or a double-click. With a handler, neither one opens or
    /// closes a row that can be selected, so the handler can wait for the user, such as in a dialog. Without one,
    /// either opens or closes a row with children, unless the row is turned off.</summary>
    [Parameter]
    public EventCallback<TItem> OnActivate { get; set; }

    /// <summary>Whether a row can be selected, so group and heading rows can't. Defaults to every row.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemSelectable { get; set; }

    /// <summary>Whether a row is turned off: it can be focused but not selected, checked or activated. A click, a
    /// double-click and Enter leave such a row as it is, and its chevron and the Left and Right arrow keys still open
    /// and close it, so its children can be reached.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemDisabled { get; set; }

    /// <summary>Shows a checkbox on each row, apart from selection. When <see cref="SelectionMode"/> is
    /// <see cref="SelectionMode.None"/> and there's no <see cref="OnActivate"/>, a click on a row without children, or
    /// Enter on it, checks or unchecks it too.</summary>
    [Parameter]
    public bool Checkable { get; set; }

    /// <summary>The keys of the checked rows. Bind it with <c>@bind-CheckedKeys</c>.</summary>
    [Parameter]
    public IReadOnlyCollection<TKey>? CheckedKeys { get; set; }

    /// <summary>Raised when checks change.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TKey>> CheckedKeysChanged { get; set; }

    /// <summary>Checking a row checks the rows inside it, and a parent shows whether all, some or none of them are
    /// checked. Defaults to true.</summary>
    [Parameter]
    public bool CascadeChecks { get; set; } = true;

    /// <summary>Shows only the rows that match and the rows they sit in, which open to show them. It runs again
    /// whenever a new delegate is passed, as markup does on every render; for one kept in a field, call
    /// <see cref="RefreshAsync"/> when what it reads changes.</summary>
    [Parameter]
    public Func<TItem, bool>? Filter { get; set; }

    /// <summary>Also shows every row inside a match.</summary>
    [Parameter]
    public bool FilterKeepsDescendants { get; set; }

    /// <summary>Shown instead of the rows when there are none.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>Whether a tree with no rows shows a message: <see cref="EmptyContent"/>, or the default one when that
    /// isn't set. Defaults to true; turn it off when the page already says the tree is empty, or when an empty tree
    /// should take no room.</summary>
    [Parameter]
    public bool ShowEmpty { get; set; } = true;

    /// <summary>Raised when <see cref="LoadChildren"/> fails; the row offers to try again. The failure is also
    /// logged as a warning, and counted in <c>trailblazor.control.failed</c> when the tree has a
    /// <see cref="TelemetryName"/>.</summary>
    [Parameter]
    public EventCallback<Exception> OnLoadFailed { get; set; }

    /// <summary>Names the tree for screen readers.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Turns the whole tree off.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words the tree shows and says to screen readers.</summary>
    [Parameter]
    public TreeViewLabels Labels { get; set; } = new();

    /// <summary>Raised when the user moves rows, by dragging them, from a row's move handle or with Alt+Shift and the
    /// arrow keys, with what moved and where to. The tree doesn't move them: apply the move to your items, so it can
    /// be undone like any other change, and the tree builds its rows again from them once this returns. Where
    /// <see cref="LoadChildren"/> gave the children of a row they moved out of or into, those children then load again.
    /// Setting it lets rows be dragged and gives each movable row a move handle. With a <see cref="MoveGroup"/>, an
    /// item from another list of the group is raised here too, with that list's id as
    /// <see cref="TreeMove{TItem}.FromList"/>: take it out of that list as you put it in the tree. A row that moves to
    /// another list is raised on that list's <c>OnMove</c> instead.</summary>
    [Parameter]
    public EventCallback<TreeMove<TItem>> OnMove { get; set; }

    /// <summary>Decides which rows can be moved. When null, every row that isn't disabled can be moved. It runs as each
    /// row renders, so keep it fast, and don't let it throw: an exception there takes the page down.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemMovable { get; set; }

    /// <summary>Asked whether a move is allowed, as a drag passes over a place, before a keyboard move, and as a
    /// row's move menu opens, about the places its Move up, down, in and out could go; the menu turns off one refused
    /// at all of its places, without saying why. Refuse with <see cref="MoveCheck.Refuse"/> and a reason, which shows
    /// beside the place and is read out. An item can never move into itself, whatever this says. With a
    /// <see cref="MoveGroup"/>, an item coming from another list of the group is asked here too, and a row leaving for
    /// another list is asked of that list's <c>CanMove</c> instead.</summary>
    [Parameter]
    public Func<TreeMove<TItem>, Task<MoveCheck>>? CanMove { get; set; }

    /// <summary>Where rows may move to, relative to the row they're dropped on: before it, after it or into it. A
    /// drag splits each row among the allowed places: with Before and After but not
    /// <see cref="TreeMovePositions.Inside"/>, a drop on a row's top half goes before it and on its bottom half after
    /// it, and a single allowed place takes the whole row. A move key for a place that isn't allowed does nothing. With
    /// only Inside, though, Alt+Shift with Up or Down files the row into the nearest showing row that takes it, and
    /// Alt+Shift+Left files it into its parent's parent. Before and After can still move a row to another parent;
    /// refuse that with <see cref="CanMove"/> to keep rows where they are. Defaults to
    /// <see cref="TreeMovePositions.All"/>.</summary>
    [Parameter]
    public TreeMovePositions MovePositions { get; set; } = TreeMovePositions.All;

    /// <summary>Where other rows may move to, relative to each item's row, for a tree such as one whose folders take rows
    /// into them and whose files don't:
    /// <c>entry => entry.IsFolder ? TreeMovePositions.All : TreeMovePositions.Before | TreeMovePositions.After</c>. It
    /// can only narrow <see cref="MovePositions"/>, so a place must be in both. It doesn't limit where the row itself
    /// moves; <see cref="ItemMovable"/> decides whether it can. A drag, the move keys and the handle's menu all follow
    /// it. When no row takes moves before or after it, set <see cref="MovePositions"/> to Inside as well, so the move
    /// keys file rows into others. It runs as each row renders, so keep it fast, and don't let it throw: an exception
    /// there takes the page down. When null, every row takes the moves in <see cref="MovePositions"/>.</summary>
    [Parameter]
    public Func<TItem, TreeMovePositions>? ItemMovePositions { get; set; }

    /// <summary>Whether each row that can move shows a move handle at its end: a menu button whose menu moves the row
    /// up, down, into the row above or out one level, as Alt+Shift and the arrow keys do, for people who can't drag
    /// or use those keys. Defaults to true; turn it off only when the app gives another way to move a row with a
    /// single click or tap, such as buttons of its own that move its items.</summary>
    [Parameter]
    public bool ShowMoveHandles { get; set; } = true;

    /// <summary>Raised when the user renames a row. F2, or <see cref="StartRenameAsync"/>, turns the row's text into a
    /// text box holding it; Enter or leaving the box saves, and Escape cancels. The tree doesn't rename the item:
    /// apply the new text to your item, or set <see cref="TreeRename{TItem}.Error"/> to keep the box open showing why
    /// not. The tree builds its rows again from your items once this returns. If a row that <see cref="LoadChildren"/>
    /// gave doesn't show the new text then, the children of the row's parent load again. Saving the text the row
    /// already has closes the box without raising it. Setting it lets rows be renamed.</summary>
    [Parameter]
    public EventCallback<TreeRename<TItem>> OnRename { get; set; }

    /// <summary>Decides which rows can be renamed. When null, every row that isn't disabled can be renamed. It runs as
    /// each row renders, so keep it fast, and don't let it throw: an exception there takes the page down.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemRenamable { get; set; }

    /// <summary>A slot below each row, such as an "insert here" button, which shows while the pointer is on the row's
    /// lower edge or the slot has keyboard focus. Until it shows, it takes the pointer only on that edge, clear of the
    /// rows' content, so a click on a row's text selects the row. Its context says where an item inserted there would
    /// go: below an open row, its first child, even in an empty parent (see <see cref="HasChildren"/>); below any other
    /// row, including an open one whose children are loading or failed to load, the place after it. The first row also
    /// has one above it. The last row of an open row's branch has slots for the place after that open row and after
    /// each enclosing open row whose branch ends there too, side by side, shallowest first.</summary>
    [Parameter]
    public RenderFragment<TreeInsertContext<TItem>>? InsertTemplate { get; set; }

    /// <summary>The height of the rows and the size of their text. Defaults to <see cref="Trailblazor.Size.Medium"/>,
    /// whose height <c>--tb-tree-item-height</c> can change.</summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>Renders only the rows in view, and a few either side, so a tree of tens of thousands of rows stays
    /// quick. Every row is then one height: the one its <see cref="Size"/> gives, or <see cref="ItemSize"/> when set.
    /// Give the tree a height to scroll in, or let the page scroll it. It needs <see cref="Items"/>, since
    /// <see cref="TbTreeItem{TItem}"/>s draw their rows where they are written.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>The height of every row, in pixels, when <see cref="Virtualize"/> is on. When null, the default, rows
    /// are as tall as their <see cref="Size"/> makes them: 32 comfortable and 28 compact for a medium tree.</summary>
    [Parameter]
    public float? ItemSize { get; set; }

    /// <summary>A label the tree's use is counted under, such as <c>"folders"</c>, so the app can see how people use it
    /// through the <c>Trailblazor</c> meter: shown when it renders, and used with the action <c>expand</c>,
    /// <c>collapse</c>, <c>select</c>, <c>check</c>, <c>activate</c>, <c>move</c> or <c>rename</c> each time the user
    /// does one, and <c>refuse</c> each time <see cref="CanMove"/> refuses a move. Only a tree with an
    /// <see cref="OnActivate"/> counts <c>activate</c>. All but <c>rename</c> and <c>refuse</c> also say whether a
    /// <c>pointer</c> or the <c>keyboard</c> did it. With a <see cref="MoveGroup"/>, a row that moves to another list
    /// counts <c>move</c> here too, or <c>refuse</c> when that list's <c>CanMove</c> refuses it, and an item that comes
    /// in counts on the list it left.
    /// A <see cref="LoadChildren"/> that fails is counted in <c>trailblazor.control.failed</c>, and each call runs in
    /// a span from the <c>Trailblazor</c> source and is timed in <c>trailblazor.load.duration</c>. Opening rows from
    /// code isn't counted, and which rows is never recorded. It names the tree, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    // The tree in a tree select's popup reports its lazy loads under the tree select's name.
    private (ControlTelemetry Telemetry, string? Name) LoadReporter =>
        Choice is null ? (Telemetry, TelemetryName) : (Choice.Telemetry, Choice.TelemetryName);

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IBrowserService Browser { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    private string TreeId => field ??= $"tb-tree-{ElementIds.For(Services).Next()}";

    private string MoveHintId => $"{TreeId}-move-hint";

    private string RenameHintId => $"{TreeId}-rename-hint";

    private string RenameErrorId => $"{TreeId}-rename-error";

    // The row that takes the tree's one tab stop: the last focused, else the first selected, else the first.
    private string? FocusId()
    {
        if (KeyOfId(_focusId) is { } focused && _rowIndex.ContainsKey(focused))
        {
            return _focusId;
        }

        var selected = _selected.Select(key => _rowIndex.GetValueOrDefault(key, _rows.Count)).Append(_rows.Count).Min();
        return selected < _rows.Count ? _rows[selected].Node.Id : _rows.Count > 0 ? _rows[0].Node.Id : null;
    }

    private object? KeyOfId(string? id) => id is not null && _byId.TryGetValue(id, out var node) ? node.Key : null;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var rowsFor = RowsFor;
        if (!rowsFor.Equals(_rowsFor))
        {
            _rowsFor = rowsFor;
            _rowsVersion++;
        }

        if (ChildContent is not null && (Items.Any() || ChildrenSelector is not null || ParentKeySelector is not null
            || LoadChildren is not null))
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)} takes {nameof(Items)} or " +
                $"{nameof(TbTreeItem<TItem>)}s, not both.");
        }

        if (ParentKeySelector is not null && (ChildrenSelector is not null || LoadChildren is not null))
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)} takes a " +
                $"{nameof(ParentKeySelector)} or a {nameof(ChildrenSelector)} and {nameof(LoadChildren)}, not both.");
        }

        if (ChildContent is not null && Virtualize)
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)} virtualizes only " +
                $"{nameof(Items)}, since {nameof(TbTreeItem<TItem>)}s draw their rows where they are written.");
        }

        if (KeySelector is null && !typeof(TKey).IsAssignableFrom(typeof(TItem)))
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)} needs a {nameof(KeySelector)} " +
                "when its items aren't their own keys.");
        }

        TakePrerenderedChildren();
        var expanded = _expanded;
        _expanded = TakeFromParent(ExpandedKeys, ref _expandedFromParent, _expanded);
        _expandedByParent ??= ReferenceEquals(expanded, _expanded) ? null : expanded;
        // A parent closing rows stops ExpandAllAsync opening new ones, as the user closing a row does.
        if (!expanded.IsSubsetOf(_expanded))
        {
            _expandAllDepth = null;
        }
        _selected = TakeFromParent(SelectedKeys, ref _selectedFromParent, _selected);
        if (SelectionMode == SelectionMode.Single
            && !EqualityComparer<TKey?>.Default.Equals(SelectedKey, _selectedKeyFromParent))
        {
            _selectedKeyFromParent = SelectedKey;
            _selected = EqualityComparer<TKey?>.Default.Equals(SelectedKey, default) ? [] : [SelectedKey!];
        }

        _checked = TakeFromParent(CheckedKeys, ref _checkedFromParent, _checked);
        // A parent render builds or lays out the rows again only when what they come from changed.
        if (!BuiltFor.Equals(_builtFor))
        {
            Rebuild();
        }
        // A filter compares by instance, since one from the same method can read new search text.
        else if (!ReferenceEquals(Filter, _flattenedFilter) || !FlattenedFor.Equals(_flattenedFor))
        {
            Flatten();
        }

        JoinMoveGroup();
    }

    private object BuiltFor => (Items, ArrangedBy);

    // Markup makes a new delegate on every render, so selectors are compared by method.
    private object ArrangedBy => (ChildContent, KeySelector?.Method, ChildrenSelector?.Method,
        ParentKeySelector?.Method, HasChildren?.Method, LoadChildren is null);

    // With a filter, an insert slot's index counts hidden rows, so it can change while the row's state doesn't.
    private bool DrawsByVersion => RowVersion is not null && (InsertTemplate is null || Filter is null);

    // A tree must hold rows, so one with none is a group; its message, when shown, can hold a button of the app's own.
    private bool IsEmpty => _rows.Count == 0 && (ChildContent is null || _itemsRegistered);

    private object FlattenedFor => (FilterKeepsDescendants, Checkable, CascadeChecks, _expanded, _checked);

    // What a row shows beyond its context. Markup makes new functions and templates on every render, so they're
    // compared by method.
    private object RowsFor => (DrawsByVersion ? null : Items, ArrangedBy, RowVersion?.Method, Classes, Labels, Disabled,
        SelectionMode, Checkable, CascadeChecks, Virtualize,
        (ItemText?.Method, ItemIcon?.Method, ItemClass?.Method, ItemAttributes?.Method, ItemSelectable?.Method,
            ItemDisabled?.Method, ItemMovable?.Method, OnMove.HasDelegate, ShowMoveHandles, MovePositions,
            ItemMovePositions?.Method, ItemRenamable?.Method, OnRename.HasDelegate),
        (ItemTemplate?.Method, ItemEndTemplate?.Method, InsertTemplate?.Method), RowsVersion);

    /// <summary>Draws every row again. Call it after changing page state that a template, or a function such as
    /// <see cref="ItemClass"/> or <see cref="ItemDisabled"/>, reads. A <see cref="RowsVersion"/> does the same
    /// whenever its value changes. A parent render draws every row again only when the items (without a
    /// <see cref="RowVersion"/>) or a tree-wide setting such as <see cref="Classes"/> or <see cref="Disabled"/> change,
    /// or a function or template changes to a different method; a row whose own state changes, such as being selected
    /// or opened, still draws again.</summary>
    public void RenderRows()
    {
        _rowsVersion++;
        StateHasChanged();
    }

    /// <summary>Builds the rows again from <see cref="Items"/> after they, or the children they hold, changed in
    /// place, or after what <see cref="KeySelector"/>, <see cref="ChildrenSelector"/>,
    /// <see cref="ParentKeySelector"/> or <see cref="HasChildren"/> read from outside the item changed; a parent render
    /// reads them again only for a new collection. Children already loaded with <see cref="LoadChildren"/> stay;
    /// <see cref="ReloadChildrenAsync"/> loads them again.</summary>
    public Task RefreshAsync()
    {
        RebuildChanged();
        StateHasChanged();
        return LoadOpenRowsAsync();
    }

    // Rebuilds the rows after the app may have changed its items in place. Without versions to say which rows changed,
    // every row draws again.
    private void RebuildChanged()
    {
        if (!DrawsByVersion)
        {
            _rowsVersion++;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        Build();
        // Items that arrive after the first render, as loaded data does, still open to the initial depth; a declared
        // row given Expanded stays as its parent says.
        if (!_initialExpandDone && _nodes.Count > 0)
        {
            _initialExpandDone = true;
            if (ExpandedKeys is null)
            {
                _expanded.UnionWith(_nodes.Values.Where(node => node.Level <= InitialExpandDepth)
                    .Where(node => node.Children.Count > 0
                        && _declared.GetValueOrDefault(node.Key)?.ExpandedGiven != true)
                    .Select(node => node.Key));
            }
        }

        Flatten();
    }

    private TreeScope<TItem> Scope => _scope ??= new(this, null);

    // The name of the cascading render count that makes declared items draw their rows again.
    internal const string TreeVersion = "TbTreeVersion";

    // Set for a tree inside another tree's row, whose clicks mustn't also select that row.
    [CascadingParameter]
    private ITreeScope? Enclosing { get; set; }

    private bool Nested => Enclosing is not null;

    // A declared row with no value is keyed by its TbTreeItem, which stays inside the tree and out of the bound keys.
    private static bool HasValue(TreeNode<TItem> node) => node.Key is not TbTreeItem<TItem>;

    // ItemAttributes first, then the declared row's own, which win on a clash because they're set closer to the row.
    private IReadOnlyDictionary<string, object>? RowAttributes(TreeNode<TItem> node, TbTreeItem<TItem>? declared,
        bool valued)
    {
        var own = declared?.AdditionalAttributes;
        if (!valued || ItemAttributes?.Invoke(node.Item) is not { } item)
        {
            return own;
        }

        if (own is null)
        {
            return item;
        }

        var merged = new Dictionary<string, object>(item);
        foreach (var (name, value) in own)
        {
            merged[name] = value;
        }

        return merged;
    }

    // A row with no value is checked only through the rows inside it, as its own check would mean nothing. A row a
    // tree select can't choose gets a checkbox only while checks cascade and it holds rows or may once they load, as
    // otherwise its check would reach nothing.
    private bool CanCheck(TreeNode<TItem> node) => Checkable
        && ((HasValue(node)
                && (Choice is null || (CascadeChecks && (node.Children.Count > 0 || node.LoadsChildren))
                    || ItemSelectable?.Invoke(node.Item) != false))
            || (CascadeChecks && node.Children.Count > 0));

    private static List<TKey> Reported(IEnumerable<object> keys) =>
        [.. keys.Where(key => key is not TbTreeItem<TItem>).Cast<TKey>()];

    // Tree items register as the tree renders them, so the tree builds its rows from them after that render.
    void ITreeItemHost<TItem>.AddItem(TbTreeItem<TItem> item, TbTreeItem<TItem>? parent)
    {
        (parent?.Children ?? _declaredRoots).Add(item);
        ItemChanged();
    }

    void ITreeItemHost<TItem>.RemoveItem(TbTreeItem<TItem> item, TbTreeItem<TItem>? parent)
    {
        (parent?.Children ?? _declaredRoots).Remove(item);
        ItemChanged();
    }

    private void ItemChanged()
    {
        _itemsChanged = true;
        StateHasChanged();
    }

    // Only a new set from the parent replaces the tree's own, so a parent rendering again doesn't undo the user.
    private static HashSet<object> TakeFromParent(IReadOnlyCollection<TKey>? fromParent,
        ref IReadOnlyCollection<TKey>? last, HashSet<object> current)
    {
        if (ReferenceEquals(fromParent, last))
        {
            return current;
        }

        last = fromParent;
        if (fromParent is null)
        {
            return current;
        }

        // The tree's own set passed back, as a binding does, keeps it, so the rows aren't laid out again for nothing.
        // Rows with no value can't be in the parent's set, so they keep their state.
        HashSet<object> taken =
            [.. fromParent.Select(key => (object)key), .. current.Where(key => key is TbTreeItem<TItem>)];
        return taken.SetEquals(current) ? current : taken;
    }

    // Rows opened by a set from the parent, such as one saved earlier, load like rows the user opens.
    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await CheckKeptChildrenAsync();
        if (_expandedByParent is { } before)
        {
            _expandedByParent = null;
            await ReportExpansionAsync(before, null);
        }

        await LoadOpenRowsAsync();
    }

    private Task LoadOpenRowsAsync() => Task.WhenAll(_expanded.Select(key => _nodes.GetValueOrDefault(key))
        .OfType<TreeNode<TItem>>().Where(node => node.LoadsChildren && !_failed.Contains(node.Key))
        .ToList().Select(LoadIfNeededAsync));

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        try
        {
            if (firstRender && RendererInfo.IsInteractive)
            {
                await AttachAsync();
            }

            if (RendererInfo.IsInteractive && (_itemsChanged || (firstRender && ChildContent is not null)))
            {
                // Declared rows the initial depth opens raise ExpandedChanged, as rows opened any other way do.
                var before = _expanded.ToHashSet();
                BuildFromItems();
                await ReportExpansionAsync(before, null);
                // Rows that appeared inside rows ExpandAllAsync opened are opened too.
                if (_expandAllDepth is { } depth)
                {
                    await SetExpandedAsync(_expanded.Union(Expandable(depth)));
                }
            }
            else if (_expandingAll && (_expandAllDepth is not { } depth || Expandable(depth).All(_expanded.Contains)))
            {
                _expandingAll = false;
                StateHasChanged();
            }

            if (_scrollAfterRender is { } scroll && scroll.Done == _scrollRendered)
            {
                _scrollAfterRender = null;
                _scrolls.Add(scroll);
                try
                {
                    var scrolled = DrawnRow(scroll.Key) is { } row ? Browser.ScrollIntoViewAsync(row)
                        : Task.CompletedTask;
                    // Waiting for the scroll's answer first would undo an arrow key pressed meanwhile.
                    var focused = scroll.Focus ? FocusRowAsync(scroll.Key, scroll.Done) : Task.CompletedTask;
                    await Task.WhenAll(scrolled, focused);
                }
                finally
                {
                    _scrolls.Remove(scroll);
                    scroll.Done.TrySetResult();
                }
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the tree went with it.
        }
    }

    private async Task FocusRowAsync(object key, TaskCompletionSource scroll)
    {
        try
        {
            // The rows take keys only once the tree's script has loaded, so focus waits for it. It then stays where it
            // is if another row was chosen, or the user went on to another control, meanwhile.
            var script = Modules.ImportAsync("./_content/Trailblazor/tree-view.js");
            if (script.IsCompleted && DrawnRow(key) is { } row)
            {
                await row.FocusAsync();
            }
            else if (!script.IsCompleted)
            {
                await FocusScope.RememberFocusAsync(Modules, _tree);
                await script;
                if (!_disposed && key.Equals(KeyOfId(_focusId)) && DrawnRow(key) is { } waiting)
                {
                    await FocusScope.FocusUnlessMovedAsync(Modules, _tree, waiting);
                }
            }
        }
        finally
        {
            if (_focusing == scroll)
            {
                _focusing = null;
            }
        }
    }

    private ElementReference? DrawnRow(object key) =>
        _rowIndex.ContainsKey(key) && _rowRefs.TryGetValue(key, out var row) ? row : null;

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/tree-view.js");
        if (_disposed)
        {
            return;
        }

        _events = DotNetObjectReference.Create(new TreeViewEvents(DispatchExceptionAsync, OnFocusAsync, OnKeyAsync,
            OnExtendAsync, OnItemOrderAsync, OnDragOverAsync, OnViewAsync, OnFindAsync, OnDragOverListAsync,
            OnDropListAsync) { Name = () => AriaLabel });
        var handle = await module.InvokeAsync<IJSObjectReference?>("createTreeView", _tree, _events);
        if (handle is null)
        {
            return;
        }

        if (_disposed)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
    }

    // Declared items that have appeared become rows only after the render they appear in, such as those of a row
    // that renders its rows once open, so until then the tree is busy.
    private bool Building => ChildContent is not null && RendererInfo.IsInteractive
        && (_itemsChanged || !_itemsRegistered || _expandingAll);

    private void BuildFromItems()
    {
        _itemsChanged = false;
        _itemsRegistered = true;
        Rebuild();
        StateHasChanged();
    }

    // Items register in the order they first render, and a keyed item can move without telling the tree, so the
    // browser reports the order of their markup.
    private Task OnItemOrderAsync(string[] ids)
    {
        var place = ids.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        SortByPlace(_declaredRoots);
        Rebuild();
        StateHasChanged();
        return Task.CompletedTask;

        void SortByPlace(List<TbTreeItem<TItem>> items)
        {
            items.Sort((first, second) =>
                place.GetValueOrDefault(first.Id).CompareTo(place.GetValueOrDefault(second.Id)));
            items.ForEach(item => SortByPlace(item.Children));
        }
    }

    /// <summary>Opens every row that has children, or only the rows down to <paramref name="depth"/>. Rows whose
    /// children haven't loaded stay closed, so this never starts a load; a <see cref="TbTreeItem{TItem}"/> with
    /// <c>HasChildren</c> opens, and so do the rows that appear inside it, and so does an empty parent that
    /// <see cref="HasChildren"/> names. A tree of <see cref="TbTreeItem{TItem}"/>s
    /// is <c>aria-busy</c> until the last row this opens has rendered.</summary>
    public async Task ExpandAllAsync(int? depth = null)
    {
        _expandAllDepth = depth ?? int.MaxValue;
        _expandingAll = ChildContent is not null;
        StateHasChanged();
        await SetExpandedAsync(_expanded.Union(Expandable(_expandAllDepth.Value)));
    }

    private IEnumerable<object> Expandable(int depth) => _nodes.Values
        .Where(node => (node.Children.Count > 0 || (node.MayHaveChildren && !node.LoadsChildren))
            && node.Level <= depth)
        .Select(node => node.Key);

    /// <summary>Closes every row.</summary>
    public Task CollapseAllAsync() => SetExpandedAsync([]);

    /// <summary>Opens the row with this key, and the rows it sits in, loading its children if they haven't
    /// loaded.</summary>
    public Task ExpandAsync(TKey key) => OpenAsync(key);

    private async Task OpenAsync(object key)
    {
        if (!_nodes.TryGetValue(key, out var node))
        {
            return;
        }

        if (Reveal(node.Ancestors().Prepend(node)))
        {
            Flatten();
            StateHasChanged();
        }

        await SetExpandedAsync(_expanded.Union(node.Ancestors().Select(ancestor => ancestor.Key)).Append(node.Key));
        await LoadIfNeededAsync(node);
    }

    /// <summary>Closes the row with this key, even one the filter opened.</summary>
    public Task CollapseAsync(TKey key) => CloseAsync(key);

    private async Task CloseAsync(object key, TbTreeItem<TItem>? asking = null)
    {
        if (_matchAncestors.Contains(key) && _closedWhileFiltering.Add(key))
        {
            Flatten();
            StateHasChanged();
        }

        await SetExpandedAsync(_expanded.Where(other => !Equals(other, key)), asking);
    }

    /// <summary>Makes the row with this key the only selected row, and raises <see cref="SelectedKeysChanged"/>, and
    /// in a single-selection tree <see cref="SelectedKeyChanged"/>, if that changes the selection. Focus stays where it
    /// is. A key no row has, or a row that can't be selected, changes nothing.</summary>
    public async Task SelectAsync(TKey key)
    {
        if (_nodes.TryGetValue(key, out var node) && CanSelect(node))
        {
            _anchor = node.Key;
            await SetSelectedAsync([node.Key], input: null, byUser: false);
            StateHasChanged();
        }
    }

    /// <summary>Finds the item of the row a <see cref="TbContextMenu"/> around the tree opened on: each row carries its
    /// key as <c>data-context-key</c>, so pass the menu's <see cref="ContextMenuContext.Key"/>. Returns false when the
    /// menu opened outside the rows, on a <see cref="TbTreeItem{TItem}"/> with no value, or on a row that's gone. Keys
    /// are unique only within one tree, so a tree or grid inside a row needs a context menu of its own.</summary>
    public bool TryGetItem(string? contextKey, [MaybeNullWhen(false)] out TItem item)
    {
        if (contextKey is not null && _byId.TryGetValue(contextKey, out var node) && HasValue(node))
        {
            item = node.Item;
            return true;
        }

        item = default;
        return false;
    }

    /// <summary>Opens the rows the row with this key sits in, and scrolls it into view, focusing it if asked. On
    /// a slow connection, the row gets focus only once the tree's script has loaded and it takes keys, and not if the
    /// user has gone on to another control by then.</summary>
    public async Task ScrollToAsync(TKey key, bool focus = false)
    {
        if (!_nodes.TryGetValue(key, out var node))
        {
            return;
        }

        if (Reveal(node.Ancestors()))
        {
            Flatten();
        }

        await SetExpandedAsync(_expanded.Union(node.Ancestors().Select(ancestor => ancestor.Key)));
        await ScrollAfterRenderAsync(node, focus);
    }

    // A tree select's popup opens at its choice. Without a filter box, the popup has already focused the tree's tab
    // stop. That is the choice unless a closed row hid it, so only then does focus move. A scroll the user asked for
    // meanwhile, with Down in the filter box, stands.
    internal Task OpenAtAsync(TKey key, bool focus) => _scrollAfterRender is not null ? Task.CompletedTask
        : ScrollToAsync(key, focus && !_rowIndex.ContainsKey(key));

    // A closed tree select's next opening starts at its choice, not at the row that had focus last.
    internal void ForgetFocus()
    {
        _focusId = null;
        StateHasChanged();
    }

    // Focus from outside, such as a tree select's filter box, goes to the first shown match or else the tab-stop row.
    internal async Task FocusRowAsync(Func<TItem, bool>? match)
    {
        var node = (match is null ? null : _rows.Where(row => row.IsItem).Select(row => row.Node)
            .FirstOrDefault(node => match(node.Item))) ?? (FocusId() is { } id ? _byId[id] : null);
        if (node is not null)
        {
            await ScrollAfterRenderAsync(node, focus: true);
        }
    }

    private async Task ScrollAfterRenderAsync(TreeNode<TItem> node, bool focus)
    {
        if (_disposed)
        {
            return;
        }

        if (focus)
        {
            _focusId = node.Id;
        }

        // A newer scroll replaces one still waiting for its render, which then ends without scrolling.
        _scrollAfterRender?.Done.TrySetResult();
        var done = new TaskCompletionSource();
        _focusing = focus ? done : null;
        _scrollAfterRender = (node.Key, focus, done);
        StateHasChanged();
        await done.Task;
    }

    // The rows to render: every one, or with Virtualize the rows in view, with the focused row, the row the browser
    // still has focus on, the row being scrolled to and their neighbors, so focus and the arrow keys always have a row
    // to land on. A static page renders all.
    private IEnumerable<int> ShownIndexes(string? focusId)
    {
        if (!Virtualize || !RendererInfo.IsInteractive)
        {
            return Enumerable.Range(0, _rows.Count);
        }

        object?[] pinned = [KeyOfId(focusId), KeyOfId(_browserFocusId), _scrollAfterRender?.Key,
            .. _scrolls.Select(scroll => scroll.Key)];
        return _window.Shown(_rows.Count, pinned.Select(key =>
            key is not null && _rowIndex.TryGetValue(key, out var index) ? index : -1));
    }

    private Task OnViewAsync(int start, int count)
    {
        if (_window.Move(start, count))
        {
            StateHasChanged();
        }

        return Task.CompletedTask;
    }

    // A virtualized tree finds typed text here, since the row it finds may not be rendered.
    private async Task OnFindAsync(string id, string typed)
    {
        var shown = _rows.Where(row => row.IsItem).Select(row => row.Node).ToList();
        var from = Moving(id);
        var index = shown.FindIndex(node => node.Id == from);
        var found = Typeahead.Find(shown.Count, place => TextOf(shown[place]), _ => false, index, typed);
        if (found >= 0)
        {
            var match = shown[found];
            if (FollowsFocus)
            {
                await SelectAsync(match, shift: false, toggle: false, "keyboard");
            }

            await ScrollAfterRenderAsync(match, focus: true);
        }
    }

    private async Task MoveFocusAsync(string id, string key, bool extend, bool follow)
    {
        if (!_byId.TryGetValue(id, out var node) || FocusTarget(node, key) is not { } target)
        {
            return;
        }

        if (extend && SelectionMode == SelectionMode.Multiple && key is "Next" or "Previous" or "First" or "Last")
        {
            await ExtendAsync(target, node);
        }
        else if (follow)
        {
            await SelectAsync(target, shift: false, toggle: false, "keyboard");
        }

        await ScrollAfterRenderAsync(target, focus: true);
    }

    // The row a key moves focus to in a virtualized tree, when the browser hasn't rendered it.
    private TreeNode<TItem>? FocusTarget(TreeNode<TItem> node, string key)
    {
        var shown = _rows.Where(row => row.IsItem).Select(row => row.Node).ToList();
        var index = shown.IndexOf(node);
        return key switch
        {
            "Next" => shown.ElementAtOrDefault(index + 1),
            "Previous" => index > 0 ? shown[index - 1] : null,
            "First" => shown.FirstOrDefault(),
            "Last" => shown.LastOrDefault(),
            _ => node.Parent,
        };
    }

    // Opening a row from code opens the rows above it too, even ones the user closed while the filter was on.
    private bool Reveal(IEnumerable<TreeNode<TItem>> nodes)
    {
        var count = _closedWhileFiltering.Count;
        _closedWhileFiltering.ExceptWith(nodes.Select(node => node.Key));
        return _closedWhileFiltering.Count != count;
    }

    // Rebuilds the nodes, then forgets the ids of keys no longer in the tree; those still in it keep theirs.
    private void Build()
    {
        BuildNodes();
        _ids.Keep(_nodes.Keys.ToHashSet());
        _rowClick.KeepOnly(_nodes.ContainsKey);
        _rowDoubleClick.KeepOnly(_nodes.ContainsKey);
        _toggle.KeepOnly(_nodes.ContainsKey);
        _toggleCheck.KeepOnly(_nodes.ContainsKey);
        // A row's template keeps the slot it was first given, so a key keeps one slot while it exists, shown or not.
        foreach (var gone in _endSlots.Keys.Where(key => !_nodes.ContainsKey(key)).ToList())
        {
            _endSlots.Remove(gone);
        }

        if (_rename is { } rename && !_nodes.ContainsKey(rename.Key))
        {
            _rename = null;
        }

        _builtFor = BuiltFor;
    }

    private void BuildNodes()
    {
        _nodes.Clear();
        _byId.Clear();
        _declared.Clear();
        _roots = [];
        // Rendered statically, each tree item shows its own row instead.
        if (ChildContent is not null)
        {
            if (RendererInfo.IsInteractive)
            {
                _roots.AddRange(_declaredRoots.Select(item => AddDeclared(item, null)));
            }

            return;
        }

        if (ParentKeySelector is not { } parentOf)
        {
            Queue<TreeNode<TItem>> loaded = [];
            _roots.AddRange(Items.Select(item => AddWithChildren(item, null, loaded)));
            // Loaded children are the tree's own copy, so once the app gives one of them another place, that place wins.
            // One that another loaded row holds too is only left out here, since that row may lose it when it reloads.
            while (loaded.TryDequeue(out var parent))
            {
                var children = _loaded[parent.Key];
                children.RemoveAll(child => IsGiven(RequiredKeyOf(child)));
                parent.Children.AddRange((GivenInside(parent.Item, parent.Key) ?? children)
                    .Where(child => !_nodes.ContainsKey(RequiredKeyOf(child)))
                    .Select(child => AddWithChildren(child, parent, loaded, inLoaded: true)));
            }

            return;
        }

        var items = Items.ToList();
        if (items.Select(parentOf).FirstOrDefault(parent => parent is not null and not TKey) is { } wrong)
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)}'s {nameof(ParentKeySelector)} " +
                $"must give a key of type {typeof(TKey).Name} or null for a root, but gave a {wrong.GetType().Name}.");
        }

        // A parent that isn't in the list leaves the item at the root, rather than losing it.
        var keys = items.Select(KeyOf).ToHashSet();
        var childrenOf = items.Where(item => parentOf(item) is { } parent && keys.Contains(parent))
            .ToLookup(item => parentOf(item)!);
        _roots.AddRange(items.Where(item => parentOf(item) is not { } parent || !keys.Contains(parent))
            .Select(item => Place(item, null)));
        if (_nodes.Count < items.Count)
        {
            throw new InvalidOperationException($"{nameof(TbTreeView<TItem, TKey>)} has items whose parents lead " +
                $"back to themselves, such as {items.Select(KeyOf).First(key => !_nodes.ContainsKey(key))}.");
        }

        TreeNode<TItem> Place(TItem item, TreeNode<TItem>? parent)
        {
            var node = Add(item, parent);
            node.Children.AddRange(childrenOf[node.Key].Select(child => Place(child, node)));
            node.MayHaveChildren = node.Children.Count == 0 && HasChildren?.Invoke(item) == true;
            return node;
        }
    }

    private TreeNode<TItem> AddDeclared(TbTreeItem<TItem> item, TreeNode<TItem>? parent)
    {
        var node = Add(item.Value, parent, item.Key);
        _declared[node.Key] = item;
        node.Children.AddRange(item.Children.Select(child => AddDeclared(child, node)));
        node.MayHaveChildren = item.HasChildren && node.Children.Count == 0;
        return node;
    }

    // A row with loaded children joins the queue, and they're added once every item the app gave has its place. Items
    // inside a loaded row can come from loads at different times, so there one that already has a place is left out.
    private TreeNode<TItem> AddWithChildren(TItem item, TreeNode<TItem>? parent, Queue<TreeNode<TItem>> loaded,
        bool inLoaded = false)
    {
        var node = Add(item, parent);
        node.LoadedChildren = _loaded.ContainsKey(node.Key);
        var given = GivenInside(item, node.Key);
        if (node.LoadedChildren)
        {
            loaded.Enqueue(node);
        }
        else if (given is not null)
        {
            node.Children.AddRange(given.Where(child => !inLoaded || !_nodes.ContainsKey(RequiredKeyOf(child)))
                .Select(child => AddWithChildren(child, node, loaded, inLoaded)));
        }
        else if (LoadChildren is not null)
        {
            node.LoadsChildren = HasChildren?.Invoke(item) ?? true;
        }

        // Only children the app gives can be an empty parent's; a row whose children loaded empty is a leaf.
        node.MayHaveChildren = node.LoadsChildren
            || (given is not null && node.Children.Count == 0 && HasChildren?.Invoke(item) == true);
        return node;
    }

    // The app may keep the children it loads on its items. Once the tree has asked for a row's children, those count only
    // while it holds a load it accepted, and not while one runs for the first time, or after one failed or was canceled.
    private IEnumerable<TItem>? GivenInside(TItem item, object key) =>
        AwaitsLoad(key) ? null : ChildrenSelector?.Invoke(item);

    internal bool AwaitsLoad(object key) => _asked.Contains(key) && !_loaded.ContainsKey(key);

    private TreeNode<TItem> Add(TItem item, TreeNode<TItem>? parent, object? key = null)
    {
        key ??= RequiredKeyOf(item);
        var id = _ids.IdOf(key);
        if (_nodes.ContainsKey(key))
        {
            throw TwoItemsWith(key);
        }

        var node = new TreeNode<TItem>(item, key, id, parent);
        _nodes[key] = node;
        _byId[id] = node;
        return node;
    }

    private static InvalidOperationException TwoItemsWith(object key) => new($"{nameof(TbTreeView<TItem, TKey>)} has " +
        $"two items with the key {key}; each item's {nameof(KeySelector)} must give a different key.");

    // The visible rows, in order, with the place each holds among its siblings.
    private void Flatten()
    {
        ComputeFilter();
        ComputeChecks();
        _rows = [];
        _rowIndex.Clear();
        Walk(_roots);
        CountInside();
        _flattenedFor = FlattenedFor;
        _flattenedFilter = Filter;
        // A row that isn't shown has no element, so its reference is dropped before anything can scroll to it.
        foreach (var hidden in _rowRefs.Keys.Where(key => !_rowIndex.ContainsKey(key)).ToList())
        {
            _rowRefs.Remove(hidden);
        }

        void Walk(List<TreeNode<TItem>> siblings)
        {
            var shown = Filter is null ? siblings : siblings.Where(node => _keep.Contains(node.Key)).ToList();
            for (var index = 0; index < shown.Count; index++)
            {
                var node = shown[index];
                _rowIndex[node.Key] = _rows.Count;
                _rows.Add(new TreeRow<TItem>(node, shown.Count, index + 1, TreeRowKind.Item));
                if (!IsOpen(node))
                {
                    continue;
                }

                // Children that load again stay in view until the new ones come.
                if (_loads.ContainsKey(node.Key) && !node.LoadedChildren)
                {
                    _rows.Add(new TreeRow<TItem>(node, 1, 1, TreeRowKind.Loading));
                }
                else if (_failed.Contains(node.Key))
                {
                    _rows.Add(new TreeRow<TItem>(node, 1, 1, TreeRowKind.Failed));
                }
                else
                {
                    Walk(node.Children);
                }
            }
        }
    }

    // How many rows each row holds below it, so the testing helpers can step over a branch a virtualized tree hasn't
    // rendered.
    private void CountInside()
    {
        _inside = new int[_rows.Count];
        var open = new Stack<int>();
        for (var index = 0; index <= _rows.Count; index++)
        {
            var level = index < _rows.Count ? LevelOf(_rows[index]) : 0;
            while (open.Count > 0 && LevelOf(_rows[open.Peek()]) >= level)
            {
                var done = open.Pop();
                _inside[done] = index - done - 1;
            }

            open.Push(index);
        }
    }

    private static int LevelOf(TreeRow<TItem> row) => row.IsItem ? row.Node.Level : row.Node.Level + 1;

    private bool IsOpen(TreeNode<TItem> node) => node.HasChildren && !_closedWhileFiltering.Contains(node.Key)
        && (_expanded.Contains(node.Key) || _matchAncestors.Contains(node.Key));

    private void ComputeFilter()
    {
        var before = _matches;
        _keep = [];
        _matches = [];
        _matchAncestors = [];
        if (Filter is not { } filter)
        {
            _closedWhileFiltering.Clear();
            return;
        }

        foreach (var node in _nodes.Values.Where(node => HasValue(node) && filter(node.Item)))
        {
            _matches.Add(node.Key);
            _keep.Add(node.Key);
            foreach (var ancestor in node.Ancestors())
            {
                _keep.Add(ancestor.Key);
                _matchAncestors.Add(ancestor.Key);
            }

            if (FilterKeepsDescendants)
            {
                _keep.UnionWith(node.Descendants().Select(descendant => descendant.Key));
            }
        }

        if (!_matches.SetEquals(before))
        {
            _closedWhileFiltering.Clear();
        }
    }

    // A parent is checked when every row inside it is, unchecked when none is, and mixed in between.
    private void ComputeChecks()
    {
        _checkStates.Clear();
        if (!Checkable)
        {
            return;
        }

        foreach (var root in _roots)
        {
            StateOf(root);
        }

        bool? StateOf(TreeNode<TItem> node)
        {
            bool? state = _checked.Contains(node.Key);
            var states = node.Children.Select(StateOf).Distinct().ToList();
            if (CascadeChecks && states.Count > 0)
            {
                state = states.Count == 1 ? states[0] : null;
            }

            _checkStates[node.Key] = state;
            return state;
        }
    }

    private Task OnFocusAsync(string id)
    {
        _browserFocusId = id;
        if (_focusing is null)
        {
            _focusId = id;
        }

        return Task.CompletedTask;
    }

    // Keys pressed while the tree is still moving focus count from where it is moving to, as they would once there.
    private string Moving(string id) => _focusing is not null && _focusId is { } target ? target : id;

    private async Task OnKeyAsync(string id, string key, bool shift, bool ctrl)
    {
        // Moving focus works in a disabled tree too, as it does among rendered rows.
        if (key is "Next" or "Previous" or "First" or "Last" or "Parent")
        {
            await MoveFocusAsync(Moving(id), key, shift && !Disabled, FollowsFocus && !ctrl);
            return;
        }

        if (!_byId.TryGetValue(id, out var node) || Disabled)
        {
            return;
        }

        // A drag resting on a closed row opens it, and the tab stop stays with the row being dragged.
        if (key == "Open")
        {
            CountOpening(node, open: true, "pointer");
            await OpenAsync(node.Key);
            StateHasChanged();
            return;
        }

        _focusId = id;
        switch (key)
        {
            case "ArrowRight":
                CountOpening(node, open: true, "keyboard");
                await OpenAsync(node.Key);
                break;
            case "ArrowLeft":
                CountOpening(node, open: false, "keyboard");
                await CloseAsync(node.Key);
                break;
            case "*":
                if (Siblings(node).Any(sibling => sibling.HasChildren && !IsOpen(sibling)))
                {
                    Telemetry.Used(TelemetryName, "expand", "keyboard");
                }

                await SetExpandedAsync(_expanded.Union(Siblings(node).Where(sibling => sibling.HasChildren)
                    .Select(sibling => sibling.Key)));
                await Task.WhenAll(Siblings(node).Select(LoadIfNeededAsync));
                break;
            case "Enter" when ChecksOnClick(node):
                await ToggleCheckAsync(node, "keyboard");
                break;
            case "Enter":
                await SelectAsync(node, shift: false, toggle: false, "keyboard");
                await ToggleAndActivateAsync(node, mayToggle: true, "keyboard");
                break;
            case " " when Checkable:
                await ToggleCheckAsync(node, "keyboard");
                break;
            case " ":
                await SelectAsync(node, shift, toggle: SelectionMode == SelectionMode.Multiple, "keyboard");
                break;
            case "Follow" when FollowsFocus:
                await SelectAsync(node, shift: false, toggle: false, "keyboard");
                break;
            case "MoveUp" or "MoveDown" or "Indent" or "Outdent" when CanDragRow(node):
                await MoveByKeyAsync(node, key, "keyboard");
                break;
            case "F2":
                await BeginRenameAsync(node);
                break;
            case "SelectAll" when SelectionMode == SelectionMode.Multiple:
                await SetSelectedAsync(_rows.Where(row => row.IsItem && CanSelect(row.Node))
                    .Select(row => row.Node.Key), "keyboard");
                break;
        }

        StateHasChanged();
    }

    private IEnumerable<TreeNode<TItem>> Siblings(TreeNode<TItem> node) => node.Parent?.Children ?? _roots;

    private bool CanDragRow(TreeNode<TItem> node) => OnMove.HasDelegate && MovePositions != TreeMovePositions.None
        && HasValue(node) && !Disabled && !IsItemDisabled(node) && ItemMovable?.Invoke(node.Item) != false;

    // Where rows may move relative to this one.
    private TreeMovePositions PositionsAt(TreeNode<TItem> node) => ItemMovePositions is not null && HasValue(node)
        ? MovePositions & ItemMovePositions(node.Item) : MovePositions;

    // The handle's menu offers the moves the keys make, each only when MovePositions allows its place, and turns off
    // one with nowhere to go, or one CanMove refuses, then the group's other lists. It's read as the menu draws, so it
    // follows the rows as they are when it opens.
    private IEnumerable<MoveChoice> MoveChoices(object key)
    {
        if (!_nodes.TryGetValue(key, out var node))
        {
            yield break;
        }

        var inside = MovePositions == TreeMovePositions.Inside;
        foreach (var (moveKey, step, position, text) in MenuSteps)
        {
            if (inside || MovePositions.Allows(position))
            {
                var refused = _menuMoves is { } asked && Equals(asked.Key, key)
                    && asked.Refused?.Contains(moveKey) == true;
                yield return new(text, refused || KeyTargets(node, moveKey).Count == 0,
                    args => MoveFromMenuAsync(key, moveKey, ControlTelemetry.InputOf(args)))
                {
                    Step = step,
                };
            }
        }

        foreach (var choice in ListChoices(key))
        {
            yield return choice;
        }
    }

    // Each menu item, by the move key it stands for, its data-move, the place it goes and its text.
    private IEnumerable<(string Key, string Step, TreeMovePosition Position, string Text)> MenuSteps =>
    [
        ("MoveUp", "up", TreeMovePosition.Before, Labels.MoveUp ?? Localizer[TbStrings.SortableMoveUp]),
        ("MoveDown", "down", TreeMovePosition.After, Labels.MoveDown ?? Localizer[TbStrings.SortableMoveDown]),
        ("Indent", "in", TreeMovePosition.Inside, Labels.MoveIn ?? Localizer[TbStrings.TreeViewMoveIn]),
        ("Outdent", "out", TreeMovePosition.After, Labels.MoveOut ?? Localizer[TbStrings.TreeViewMoveOut]),
    ];

    // As the menu opens, CanMove is asked about each move's places, and the moves it refuses everywhere turn off. The
    // answers are dropped as the menu closes, so the next opening starts afresh, and an opening that's closed or
    // replaced stops asking, since an app's CanMove may not allow overlapping calls.
    private async Task CheckMenuMovesAsync(object key, bool open)
    {
        if (!open || CanMove is null || !_nodes.TryGetValue(key, out var node))
        {
            if (Equals(_menuMoves?.Key, key))
            {
                _menuMoves = null;
            }

            return;
        }

        var asked = new MenuMoves(key, null);
        _menuMoves = asked;
        var refused = new HashSet<string>();
        foreach (var (moveKey, _, _, _) in MenuSteps)
        {
            var allowed = false;
            foreach (var (target, position) in KeyTargets(node, moveKey))
            {
                var check = (await CheckDropAsync([node], target, position)).Check;
                if (!ReferenceEquals(_menuMoves, asked))
                {
                    return;
                }

                if (check.Allowed)
                {
                    allowed = true;
                    break;
                }
            }

            if (!allowed)
            {
                refused.Add(moveKey);
            }
        }

        _menuMoves = asked with { Refused = refused };
        StateHasChanged();
    }

    // A menu item's click doesn't draw the tree again, so the tree draws itself once the move is counted.
    private async Task MoveFromMenuAsync(object key, string moveKey, string input)
    {
        await CountedAsync(() => OnNodeAsync(key, async node =>
        {
            _focusId = node.Id;
            if (CanDragRow(node))
            {
                await MoveByKeyAsync(node, moveKey, input);
            }
        }));
        StateHasChanged();
    }

    private string HandleLabel(TreeNode<TItem> node) => string.Format(CultureInfo.CurrentCulture,
        Labels.Handle ?? Localizer[TbStrings.SortableHandle], TextOf(node));

    // A slot below an open row inserts its first child, even in an empty one, unless its children are loading or
    // failed to load; otherwise it inserts just after the row. A row with no value can't be named as the parent, so no
    // slot goes inside one.
    private TreeInsertContext<TItem>? InsertBelow(TreeNode<TItem> node) =>
        InsertParent(node) != node ? InsertAfter(node) : HasValue(node) ? new(node.Item, 0) : null;

    private TreeInsertContext<TItem>? InsertAfter(TreeNode<TItem> node) =>
        node.Parent is { } parent && !HasValue(parent) ? null
            : new(node.Parent is null ? default : node.Parent.Item, Siblings(node).ToList().IndexOf(node) + 1);

    // Open rows whose branch ends at this row, nearest first: each one the next row isn't inside, this row included
    // when it's open and empty.
    private IEnumerable<TreeNode<TItem>> BranchesEndedAt(int index)
    {
        var node = _rows[index].Node;
        var nextLevel = index + 1 < _rows.Count ? LevelOf(_rows[index + 1]) : 1;
        IEnumerable<TreeNode<TItem>> open = InsertParent(node) == node ? [node, .. node.Ancestors()] : node.Ancestors();
        return open.TakeWhile(branch => branch.Level >= nextLevel);
    }

    // The last row of an open branch has a slot after each open row the branch ends, shallowest first, beside its own,
    // so an item can go after an open row as well as among its children.
    private List<InsertPlace> InsertsBelow(TreeNode<TItem> node, int index)
    {
        List<InsertPlace> places = [];
        foreach (var branch in BranchesEndedAt(index).Reverse())
        {
            if (InsertAfter(branch) is { } after)
            {
                places.Add(new(after, branch.Parent));
            }
        }

        if (InsertBelow(node) is { } own)
        {
            places.Add(new(own, InsertParent(node), Own: true));
        }

        return places;
    }

    // A slot's place and the row its item would go inside, null among the roots, which sets the level it sits at.
    private readonly record struct InsertPlace(TreeInsertContext<TItem> Context, TreeNode<TItem>? Parent,
        bool Own = false)
    {
        public int Level => (Parent?.Level ?? 0) + 1;
    }

    // The parents of the slots after the open rows this row ends, with their versions, so the row draws again when one
    // changes. A slot's index changes only with a sibling before its open row, which moves this row too.
    private int InsertsVersion(int index)
    {
        var version = new HashCode();
        foreach (var branch in BranchesEndedAt(index))
        {
            version.Add(branch.Parent?.Key);
            version.Add(branch.Parent is { } parent ? RowVersion?.Invoke(parent.Item) : null);
        }

        return version.ToHashCode();
    }

    private TreeNode<TItem>? InsertParent(TreeNode<TItem> node) =>
        IsOpen(node) && !node.LoadsChildren ? node : node.Parent;

    // A row inside another row that moves goes with it, so only the outermost rows are moved.
    private List<TreeNode<TItem>> NodesOf(IEnumerable<string> ids)
    {
        var nodes = ids.Select(id => _byId.GetValueOrDefault(id)).OfType<TreeNode<TItem>>().ToList();
        return [.. nodes.Where(node => !node.Ancestors().Any(nodes.Contains))];
    }

    // Whether the move is allowed, and whether CanMove refused it rather than the tree's own rules.
    private async Task<(MoveCheck Check, bool AppRefused)> CheckDropAsync(IReadOnlyList<TreeNode<TItem>> sources,
        TreeNode<TItem> target, TreeMovePosition position)
    {
        // A row with no value can't be named to the app as the place a move goes, and a place the tree doesn't allow
        // is refused without a reason, as there is nothing the user could change.
        if (sources.Count == 0 || !sources.All(CanDragRow) || !HasValue(target)
            || !PositionsAt(target).Allows(position))
        {
            return (new(false), false);
        }

        // Beside or inside one of its own descendants, an item would move into itself.
        if (sources.Any(source => source == target || target.Ancestors().Contains(source)))
        {
            return (MoveCheck.Refuse(Labels.CantMoveIntoItself ?? Localizer[TbStrings.TreeViewCantMoveIntoItself]),
                false);
        }

        if (CanMove is null)
        {
            return (MoveCheck.Allow, false);
        }

        var check = await CanMove(MoveOf(sources, target, position));
        return (check, !check.Allowed);
    }

    // A move within the tree names the tree as both of its lists.
    private TreeMove<TItem> MoveOf(IReadOnlyList<TreeNode<TItem>> sources, TreeNode<TItem> target,
        TreeMovePosition position) =>
        new([.. sources.Select(source => source.Item)], target.Item, position)
        {
            FromList = MoveListId,
            ToList = MoveListId,
        };

    private async Task<MoveCheck> OnDragOverAsync(string[] ids, string targetId, TreeMovePosition position) =>
        _byId.TryGetValue(targetId, out var target) ? (await CheckDropAsync(NodesOf(ids), target, position)).Check
            : new MoveCheck(false);

    // A drop arrives as an event on the tree rather than a script call, so a bUnit test can raise it too.
    private Task OnDropAsync(TreeDropEventArgs args) => CountedAsync(async () =>
    {
        if (_byId.TryGetValue(args.Target, out var target))
        {
            await DropAsync(NodesOf(args.Rows), target, args.Position);
        }
    });

    // A move key tries each place its targets offer, nearest first, and the nearest refusal is read out when none
    // takes the row.
    private async Task MoveByKeyAsync(TreeNode<TItem> node, string key, string input)
    {
        string? refusal = null;
        var appRefused = false;
        foreach (var (target, position) in KeyTargets(node, key))
        {
            var (check, byApp) = await CheckDropAsync([node], target, position);
            if (check.Allowed)
            {
                await ApplyMoveAsync([node], target, position, input, keepFocus: true);
                return;
            }

            refusal ??= check.Reason;
            appRefused |= byApp;
        }

        if (appRefused)
        {
            Telemetry.Used(TelemetryName, "refuse");
        }

        if (refusal is not null)
        {
            Announcer.Polite(refusal);
        }
    }

    // A move key sends the row before or after its neighbor, into the row above as its last child, or after its
    // parent. A tree whose rows only go into others files a row into the nearest showing row that takes it (Up, Down)
    // or into its parent's parent (Left), so the keys reach what a drag can; Right files it into the row above as
    // usual.
    private List<(TreeNode<TItem> Target, TreeMovePosition Position)> KeyTargets(TreeNode<TItem> node, string key)
    {
        if (MovePositions == TreeMovePositions.Inside && key != "Indent")
        {
            var shown = _rows.Where(row => row.IsItem).Select(row => row.Node).ToList();
            var at = shown.IndexOf(node);
            IEnumerable<TreeNode<TItem>> targets = key switch
            {
                "MoveUp" => shown.Take(at).Reverse().Where(row => row != node.Parent),
                "MoveDown" => shown.Skip(at + 1).Where(row => !row.Ancestors().Contains(node)),
                _ => node.Parent?.Parent is { } grandparent ? [grandparent] : [],
            };
            return [.. targets.Where(target => PositionsAt(target).Allows(TreeMovePosition.Inside))
                .Select(target => (target, TreeMovePosition.Inside))];
        }

        // Above a row is also below the one before it, so a place that ItemMovePositions leaves out on the first row
        // may still be reached from the second.
        (TreeNode<TItem>? Target, TreeMovePosition Position)[] places = key switch
        {
            "MoveUp" => [(Beside(node, -1), TreeMovePosition.Before), (Beside(node, -2), TreeMovePosition.After)],
            "MoveDown" => [(Beside(node, 1), TreeMovePosition.After), (Beside(node, 2), TreeMovePosition.Before)],
            "Indent" => [(Beside(node, -1), TreeMovePosition.Inside)],
            _ => node.Parent is { } parent
                ? [(parent, TreeMovePosition.After), (Beside(parent, 1), TreeMovePosition.Before)] : [],
        };
        return [.. places.Where(place => MovePositions.Allows(places[0].Position) && place.Target is not null
            && PositionsAt(place.Target).Allows(place.Position)).Take(1).Select(place => (place.Target!, place.Position))];

        // The sibling this many places away among those a filter keeps.
        TreeNode<TItem>? Beside(TreeNode<TItem> from, int by)
        {
            var siblings = Siblings(from).Where(sibling => Filter is null || _keep.Contains(sibling.Key)).ToList();
            return siblings.ElementAtOrDefault(siblings.IndexOf(from) + by);
        }
    }

    // The app moves the items; the tree opens a target they went into and says what moved, or why it didn't.
    private async Task DropAsync(IReadOnlyList<TreeNode<TItem>> sources, TreeNode<TItem> target,
        TreeMovePosition position)
    {
        var (check, appRefused) = await CheckDropAsync(sources, target, position);
        if (!check.Allowed)
        {
            if (appRefused)
            {
                Telemetry.Used(TelemetryName, "refuse");
            }

            if (check.Reason is { } reason)
            {
                Announcer.Polite(reason);
            }

            return;
        }

        await ApplyMoveAsync(sources, target, position, "pointer", keepFocus: false);
    }

    private async Task ApplyMoveAsync(IReadOnlyList<TreeNode<TItem>> sources, TreeNode<TItem> target,
        TreeMovePosition position, string input, bool keepFocus)
    {
        var moved = sources.Count == 1 ? TextOf(sources[0])
            : string.Format(CultureInfo.CurrentCulture,
                Labels.ItemCount ?? Localizer.Plural(TbStrings.TreeViewItemCount, sources.Count), sources.Count);
        var said = position switch
        {
            TreeMovePosition.Before => Labels.MovedBefore ?? Localizer[TbStrings.TreeViewMovedBefore],
            TreeMovePosition.After => Labels.MovedAfter ?? Localizer[TbStrings.TreeViewMovedAfter],
            _ => Labels.MovedInside ?? Localizer[TbStrings.TreeViewMovedInside],
        };
        Telemetry.Used(TelemetryName, "move", input);
        await OnMove.InvokeAsync(MoveOf(sources, target, position));
        // The app applies a move to its items, often in place, so the rows are built again from them.
        RebuildChanged();
        StateHasChanged();
        Announcer.Polite(string.Format(CultureInfo.CurrentCulture, said, moved, TextOf(target)));
        var loaded = await ReloadParentsAsync(keepFocus, [.. sources.Select(source => source.Parent),
            position == TreeMovePosition.Inside ? target : target.Parent]);
        if (position == TreeMovePosition.Inside)
        {
            await ExpandAsync((TKey)target.Key);
        }

        // Blazor moves the row's element to its new place, which takes focus off it, so it gets focus back.
        if (keepFocus)
        {
            await FocusAfterLoadAsync((TKey)sources[0].Key, loaded);
        }
    }

    // A parent row that can't be selected opens or closes on a click, as a sidebar's heading does. A double-click's
    // second click and its dblclick leave it alone, so the row toggles once.
    private bool TogglesOnClick(TreeNode<TItem> node) => node.HasChildren && !CanSelect(node) && !IsItemDisabled(node);

    // A row checks like a checkbox's label where a click and Enter have nothing else to do: in a tree select, and on a
    // row without children in a tree that selects and activates nothing.
    private bool ChecksOnClick(TreeNode<TItem> node) => Checkable && (Choice is not null
        || (SelectionMode == SelectionMode.None && !node.HasChildren && !OnActivate.HasDelegate));

    // Counts in finally, after the app's callbacks in the handler, since the row shows the change before they run.
    private async Task CountedAsync(Func<Task> handler)
    {
        try
        {
            await handler();
        }
        finally
        {
            _commits++;
        }
    }

    // A row's handlers find its node as they run, since a rebuild, such as after a lazy load, makes new nodes. A
    // key that finds none usually belongs to a row that was just removed, or else its equality or hash code changed.
    private Task OnNodeAsync(object key, Func<TreeNode<TItem>, Task> handle)
    {
        if (_nodes.TryGetValue(key, out var node))
        {
            return handle(node);
        }

        Services.GetService<ILoggerFactory>()?.CreateLogger(GetType()).TreeEventDropped(
            TelemetryName ?? AriaLabel ?? "(unnamed)",
            // Without a KeySelector the key is the item itself, which may hold personal data, so a key that isn't text
            // or IFormattable is written as its type.
            KeySelector is not null || key is string or IFormattable ? key : $"of type {key.GetType().Name}");
        return Task.CompletedTask;
    }

    private async Task OnRowClickAsync(TreeNode<TItem> node, MouseEventArgs args)
    {
        _focusId = node.Id;
        if (Disabled)
        {
            return;
        }

        if (TogglesOnClick(node))
        {
            if (args.Detail < 2)
            {
                await ToggleAsync(node, ControlTelemetry.InputOf(args));
            }
        }
        else if (ChecksOnClick(node))
        {
            await ToggleCheckAsync(node, ControlTelemetry.InputOf(args));
        }
        else
        {
            await SelectAsync(node, args.ShiftKey, toggle: args.CtrlKey || args.MetaKey,
                ControlTelemetry.InputOf(args));
        }
    }

    private async Task OnRowDoubleClickAsync(TreeNode<TItem> node)
    {
        if (!Disabled)
        {
            await ToggleAndActivateAsync(node, mayToggle: !TogglesOnClick(node), "pointer");
        }
    }

    // With an OnActivate, a row that can be selected is left as it is. Any toggle starts before the handler, which
    // may wait on a dialog: a toggle after it would go by whether the row was open once the dialog closed. The
    // handler doesn't wait for the row's children to load. A row that is turned off is left as it is too, as a
    // click leaves it; its chevron and the arrow keys still open it, since its children might not be turned off.
    private Task ToggleAndActivateAsync(TreeNode<TItem> node, bool mayToggle, string input)
    {
        var toggles = mayToggle && node.HasChildren && !IsItemDisabled(node)
            && !(OnActivate.HasDelegate && CanSelect(node));
        return Task.WhenAll(toggles ? ToggleAsync(node, input) : Task.CompletedTask, ActivateAsync(node, input));
    }

    private async Task ToggleAsync(TreeNode<TItem> node, string input)
    {
        _focusId = node.Id;
        if (Disabled)
        {
            return;
        }

        CountOpening(node, open: !IsOpen(node), input);
        if (IsOpen(node))
        {
            await CloseAsync(node.Key);
        }
        else
        {
            await OpenAsync(node.Key);
        }
    }

    // ExpandAsync and CollapseAsync serve code too, so only the user's clicks and keys count, when they change a row.
    private void CountOpening(TreeNode<TItem> node, bool open, string input)
    {
        if (node.HasChildren && open != IsOpen(node))
        {
            Telemetry.Used(TelemetryName, open ? "expand" : "collapse", input);
        }
    }

    private Task ActivateAsync(TreeNode<TItem> node, string input)
    {
        if (!OnActivate.HasDelegate || !HasValue(node) || IsItemDisabled(node))
        {
            return Task.CompletedTask;
        }

        Telemetry.Used(TelemetryName, "activate", input);
        return OnActivate.InvokeAsync(node.Item);
    }

    private bool FollowsFocus => SelectionFollowsFocus && SelectionMode == SelectionMode.Single && !Disabled;

    private bool CanSelect(TreeNode<TItem> node) => SelectionMode != SelectionMode.None && HasValue(node)
        && ItemSelectable?.Invoke(node.Item) != false && !IsItemDisabled(node);

    private ContentSlot EndSlotOf(object key)
    {
        if (!_endSlots.TryGetValue(key, out var slot))
        {
            slot = _endSlots[key] = new();
            slot.Changed += () =>
            {
                if (!_slottedEnds && slot.Content is not null)
                {
                    _slottedEnds = true;
                    _rowsVersion++;
                    StateHasChanged();
                }
            };
        }

        return slot;
    }

    private bool IsItemDisabled(TreeNode<TItem> node) => _declared.GetValueOrDefault(node.Key)?.Disabled == true
        || (HasValue(node) && ItemDisabled?.Invoke(node.Item) == true);

    // Without a KeySelector, OnParametersSet has checked that the items are keys.
    private object KeyOf(TItem item) => KeySelector is null ? item! : KeySelector(item);

    private object RequiredKeyOf(TItem item) => KeyOf(item) ?? throw new InvalidOperationException(
        $"{nameof(TbTreeView<TItem, TKey>)}'s {nameof(KeySelector)} gave an item a null key; every item needs a key.");

    object ITreeItemHost<TItem>.KeyOf(TItem item) => KeyOf(item);

    void ITreeItemHost<TItem>.ItemChanged() => ItemChanged();

    // A declared item's row, or nothing while it is hidden in a closed row, filtered out or not yet built.
    RenderFragment? ITreeItemHost<TItem>.RowOf(TbTreeItem<TItem> item) => _rowIndex.TryGetValue(item.Key, out var index)
        ? builder => RenderRow(builder, _rows[index], index, null, FocusId())
        : null;

    // Opening leaves the rows around it as they are, as their own Expanded may say, but undoes a close made while
    // filtering.
    Task ITreeItemHost<TItem>.SetExpandedAsync(TbTreeItem<TItem> item, bool open)
    {
        if (!open)
        {
            return CloseAsync(item.Key, item);
        }

        if (_nodes.TryGetValue(item.Key, out var node) && Reveal([node]))
        {
            Flatten();
        }

        return SetExpandedAsync(_expanded.Append(item.Key), item);
    }

    bool ITreeItemHost<TItem>.IsOpen(TbTreeItem<TItem> item) =>
        _rowIndex.TryGetValue(item.Key, out var index) && IsOpen(_rows[index].Node);

    bool ITreeItemHost<TItem>.HasCheck(TbTreeItem<TItem> item) =>
        _rowIndex.TryGetValue(item.Key, out var index) && CanCheck(_rows[index].Node);

    // An interactive tree draws an item with a value from its ItemTemplate, when it has one.
    bool ITreeItemHost<TItem>.DrawsItsRow(TbTreeItem<TItem> item) =>
        ItemTemplate is null || !item.HasValue || !RendererInfo.IsInteractive;

    private async Task OnExtendAsync(string id, string from)
    {
        if (Disabled || !_byId.TryGetValue(id, out var node))
        {
            return;
        }

        _focusId = id;
        await ExtendAsync(node, _byId.GetValueOrDefault(from) ?? node);
        StateHasChanged();
    }

    // When the row last chosen is missing or hidden, the range starts at the row the keys moved from, as in a file
    // list.
    private Task ExtendAsync(TreeNode<TItem> target, TreeNode<TItem> from)
    {
        if ((_anchor is null || !_rowIndex.ContainsKey(_anchor)) && CanSelect(from))
        {
            _anchor = from.Key;
        }

        return SelectAsync(target, shift: true, toggle: false, "keyboard");
    }

    // Shift selects from the last row chosen without it, while that row is shown; Ctrl or Cmd adds or removes one row.
    private Task SelectAsync(TreeNode<TItem> node, bool shift, bool toggle, string input)
    {
        if (!CanSelect(node))
        {
            return Task.CompletedTask;
        }

        if (SelectionMode == SelectionMode.Single)
        {
            _anchor = node.Key;
            return ChooseAsync(node.Key, input);
        }

        if (shift && _anchor is not null && _rowIndex.ContainsKey(_anchor))
        {
            var keys = _rows.Where(row => row.IsItem).Select(row => row.Node).ToList();
            var from = keys.FindIndex(other => Equals(other.Key, _anchor));
            var to = keys.FindIndex(other => Equals(other.Key, node.Key));
            var range = keys.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1).Where(CanSelect)
                .Select(other => other.Key);
            return SetSelectedAsync(toggle ? _selected.Union(range) : range, input);
        }

        _anchor = node.Key;
        return SetSelectedAsync(!toggle ? [node.Key]
            : _selected.Contains(node.Key) ? _selected.Where(other => !Equals(other, node.Key))
            : _selected.Append(node.Key), input);
    }

    private async Task ToggleCheckAsync(TreeNode<TItem> node, string input)
    {
        if (Disabled || !CanCheck(node) || IsItemDisabled(node))
        {
            return;
        }

        Telemetry.Used(TelemetryName, "check", input);
        // A cascade sets the rows it can reach, unchecking them once all the rows with nothing inside are checked, as a
        // tree select's value from outside carries no heading's key.
        var reached = CascadeChecks ? EnabledDescendants(node).ToList() : [];
        var check = reached.Count == 0 ? !_checked.Contains(node.Key)
            : !reached.Where(each => each.Children.Count == 0).All(each => _checked.Contains(each.Key));
        var keys = new HashSet<object>(_checked);
        foreach (var each in reached.Prepend(node))
        {
            if (check)
            {
                keys.Add(each.Key);
            }
            else
            {
                keys.Remove(each.Key);
            }
        }

        if (CascadeChecks)
        {
            KeepParentsInStep(keys);
        }

        _checked = keys;
        Flatten();
        await CheckedKeysChanged.InvokeAsync(Reported(_checked));
    }

    // A parent's key follows its rows, from the deepest up, so the set lists exactly the rows that show as checked.
    private void KeepParentsInStep(HashSet<object> keys)
    {
        foreach (var root in _roots)
        {
            Visit(root);
        }

        bool Visit(TreeNode<TItem> node)
        {
            if (node.Children.Count == 0)
            {
                return keys.Contains(node.Key);
            }

            // Every child is visited, so parents deeper down are put in step too.
            var all = node.Children.Select(Visit).ToList().All(isChecked => isChecked);
            if (all)
            {
                keys.Add(node.Key);
            }
            else
            {
                keys.Remove(node.Key);
            }

            return all;
        }
    }

    // A cascade passes over turned-off rows, which can't be checked.
    private IEnumerable<TreeNode<TItem>> EnabledDescendants(TreeNode<TItem> node) =>
        node.Descendants().Where(descendant => !IsItemDisabled(descendant));

    private async Task SetExpandedAsync(IEnumerable<object> keys, TbTreeItem<TItem>? asking = null)
    {
        var expanded = keys.ToHashSet();
        if (expanded.SetEquals(_expanded))
        {
            return;
        }

        if (!_expanded.IsSubsetOf(expanded))
        {
            _expandAllDepth = null;
        }

        var before = _expanded;
        _expanded = expanded;
        Flatten();
        // Called from code as well as from events, so the tree renders the change itself.
        StateHasChanged();
        // Closing a row that is loading stops the load, which starts again if it ends while the row still counts as open.
        foreach (var closed in before.Except(expanded).Where(_loads.ContainsKey).ToList())
        {
            await _loads[closed].Cancel.CancelAsync();
        }

        await ExpandedKeysChanged.InvokeAsync(Reported(_expanded));
        await ReportExpansionAsync(before, asking);
    }

    // Declared rows that opened or closed raise ExpandedChanged, all but the one whose parent asked for it.
    private async Task ReportExpansionAsync(HashSet<object> before, TbTreeItem<TItem>? asking)
    {
        foreach (var item in _declared.Values.Where(item => item != asking).ToList())
        {
            if (before.Contains(item.Key) != _expanded.Contains(item.Key))
            {
                await item.ReportExpandedAsync(_expanded.Contains(item.Key));
            }
        }
    }

    private async Task ChooseAsync(object key, string input)
    {
        await SetSelectedAsync([key], input);
        if (Choice is not null)
        {
            await Choice.ChosenAsync(key);
        }
    }

    private async Task SetSelectedAsync(IEnumerable<object> keys, string? input, bool byUser = true)
    {
        var selected = keys.ToHashSet();
        if (selected.SetEquals(_selected))
        {
            return;
        }

        // Only a selection the user changed counts, not one SelectAsync makes.
        if (byUser)
        {
            Telemetry.Used(TelemetryName, "select", input);
        }

        // A change to one row is heard on that row; a change to several says how many are selected now.
        var added = selected.Count(key => !_selected.Contains(key));
        if (byUser && Math.Max(added, _selected.Count(key => !selected.Contains(key))) > 1)
        {
            Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                Labels.SelectedCount ?? Localizer[TbStrings.TreeViewSelectedCount], selected.Count));
        }

        _selected = selected;
        var reported = Reported(_selected);
        await SelectedKeysChanged.InvokeAsync(reported);
        if (SelectionMode == SelectionMode.Single)
        {
            await SelectedKeyChanged.InvokeAsync(reported.FirstOrDefault());
        }
    }

    private Task LoadIfNeededAsync(TreeNode<TItem> node) =>
        node.LoadsChildren && !_loads.ContainsKey(node.Key) && _expanded.Contains(node.Key)
            ? LoadChildrenOfAsync(node) : Task.CompletedTask;

    /// <summary>Loads the children of the row with this key again with <see cref="LoadChildren"/>, such as after the
    /// app added or deleted one on the server. The old ones stay in view until the new ones come, and the rows open
    /// among them stay open. A load that fails is announced and raised on <see cref="OnLoadFailed"/>, and the old
    /// children stay. A key no row has, or a row whose children haven't loaded, changes nothing.</summary>
    public Task ReloadChildrenAsync(TKey key) => ReloadAsync(key);

    private async Task ReloadAsync(object key)
    {
        // A load that is already running may have started before the change.
        while (_loads.TryGetValue(key, out var running))
        {
            await running.Done.Task;
        }

        if (!_disposed && _nodes.TryGetValue(key, out var node) && node.LoadedChildren)
        {
            await LoadChildrenOfAsync(node);
        }
    }

    // Loaded children are the tree's own copy, which the app can't change, so once it has moved or renamed one, the
    // rows that held it or hold it now load theirs again. Returns whether rows may have loaded.
    private async Task<bool> ReloadParentsAsync(bool keepFocus, params IEnumerable<TreeNode<TItem>?> parents)
    {
        if (LoadChildren is null)
        {
            return false;
        }

        if (keepFocus)
        {
            await FocusScope.RememberFocusAsync(Modules, _tree);
        }

        // New Items the app's handler set arrive with the app's render, which waits until this one yields.
        await Task.Yield();
        await Task.WhenAll(parents.OfType<TreeNode<TItem>>().Select(parent => parent.Key).Distinct()
            .Where(key => _loaded.ContainsKey(key) || _loads.ContainsKey(key)).ToList().Select(ReloadAsync));
        return true;
    }

    // Once rows have loaded, the user may have gone on to another control, where focus then stays.
    private async Task FocusAfterLoadAsync(TKey key, bool loaded)
    {
        await ScrollToAsync(key, focus: !loaded);
        if (loaded && DrawnRow(key) is { } row)
        {
            await FocusScope.FocusUnlessMovedAsync(Modules, _tree, row);
        }
    }

    private async Task LoadChildrenOfAsync(TreeNode<TItem> node)
    {
        if (LoadChildren is not { } load)
        {
            return;
        }

        using var cancel = new CancellationTokenSource();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loaded = false;
        Exception? failure = null;
        _loads[node.Key] = (cancel, done);
        _asked.Add(node.Key);
        _failed.Remove(node.Key);
        Flatten();
        StateHasChanged();
        var reporter = LoadReporter;
        var call = reporter.Telemetry.StartCall(reporter.Name, "load");
        try
        {
            List<TItem> children = [.. await load(node.Item, cancel.Token)];
            KeepLoaded(node, children);
            loaded = true;
            call?.Finish(cancel.IsCancellationRequested ? "canceled" : "succeeded", children.Count);
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            // The row was closed while its children loaded, so they load again when it opens; a loader may report
            // the cancel with its own exception.
            call?.Finish("canceled");
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            if (!node.LoadedChildren)
            {
                _failed.Add(node.Key);
            }

            Announcer.Polite(LoadFailedLabel);
            reporter.Telemetry.Failed(reporter.Name, AriaLabel, "load", exception);
            failure = exception;
        }
        finally
        {
            _loads.Remove(node.Key);
            done.SetResult();
        }

        // Raised once the load has ended, since the app's handler may load the children again.
        if (failure is not null)
        {
            await OnLoadFailed.InvokeAsync(failure);
        }

        if (_disposed)
        {
            return;
        }

        if (cancel.IsCancellationRequested && !loaded)
        {
            _loaded.Remove(node.Key);
        }

        Build();
        Choice?.ChildrenLoaded();
        // A row opened again before its canceled load ended starts a new one now.
        if (cancel.IsCancellationRequested && _nodes.TryGetValue(node.Key, out var reopened) && reopened.LoadsChildren
            && _expanded.Contains(node.Key))
        {
            await LoadChildrenOfAsync(reopened);
            return;
        }

        if (node.LoadedChildren)
        {
            // Children loaded again may be the same items, changed in place.
            _rowsVersion += DrawsByVersion ? 0 : 1;
        }
        else if (CheckLoadedChildren(node.Key))
        {
            await CheckedKeysChanged.InvokeAsync(Reported(_checked));
        }

        Flatten();
        StateHasChanged();
    }

    // Data can change between two loads, so another row may still hold a child, or an item inside one. This load is the
    // newer one, so the other row loses it. A child with the key of an item the app gave, of this row or of one above
    // it fails the load.
    private void KeepLoaded(TreeNode<TItem> parent, List<TItem> children)
    {
        parent = _nodes.GetValueOrDefault(parent.Key) ?? parent;
        HashSet<object> above = [parent.Key, .. parent.Ancestors().Select(row => row.Key)];
        HashSet<object> taken = [];
        foreach (var key in children.Select(RequiredKeyOf))
        {
            if (IsGiven(key) || above.Contains(key) || !taken.Add(key))
            {
                throw TwoItemsWith(key);
            }
        }

        children.ForEach(TakeInside);
        foreach (var (_, others) in _loaded.Where(loaded => !Equals(loaded.Key, parent.Key)))
        {
            others.RemoveAll(child => taken.Contains(RequiredKeyOf(child)));
        }

        _loaded[parent.Key] = children;

        void TakeInside(TItem item)
        {
            foreach (var child in GivenInside(item, RequiredKeyOf(item)) ?? [])
            {
                if (RequiredKeyOf(child) is var key && !above.Contains(key) && taken.Add(key))
                {
                    TakeInside(child);
                }
            }
        }
    }

    // Whether a row with this key is in the items the app gave, rather than among loaded children.
    private bool IsGiven(object key) =>
        _nodes.TryGetValue(key, out var row) && !row.Ancestors().Any(outer => outer.LoadedChildren);

    // The children loaded so far for a tree select, which shows their text in its field.
    internal IReadOnlyList<TItem>? LoadedInside(TKey key) => _loaded.GetValueOrDefault(key);

    // A row checked before its children loaded checks them too, as a cascade would have.
    private bool CheckLoadedChildren(object key)
    {
        if (!Checkable || !CascadeChecks || !_checked.Contains(key) || !_nodes.TryGetValue(key, out var loaded))
        {
            return false;
        }

        _checked.UnionWith(EnabledDescendants(loaded).Select(descendant => descendant.Key));
        KeepParentsInStep(_checked);
        return true;
    }

    private Task RetryAsync(TreeNode<TItem> node)
    {
        _failed.Remove(node.Key);
        return LoadIfNeededAsync(node);
    }

    /// <summary>Turns the text of the row with this key into a text box holding it, selected, as F2 does, after opening
    /// the rows it sits in and scrolling it into view. A key no row has, or a row that can't be renamed, changes
    /// nothing.</summary>
    public async Task StartRenameAsync(TKey key)
    {
        if (_nodes.TryGetValue(key, out var node))
        {
            await BeginRenameAsync(node);
        }
    }

    private bool CanRename(TreeNode<TItem> node) => OnRename.HasDelegate && HasValue(node) && !Disabled
        && !IsItemDisabled(node) && ItemRenamable?.Invoke(node.Item) != false;

    private async Task BeginRenameAsync(TreeNode<TItem> node)
    {
        if (!CanRename(node))
        {
            return;
        }

        if (!Equals(_rename?.Key, node.Key))
        {
            _rename = new(node.Key, TextOf(node), null);
        }

        _focusId = node.Id;
        await ScrollToAsync((TKey)node.Key);
        if (_handle is not null && Equals(_rename?.Key, node.Key))
        {
            try
            {
                await _handle.InvokeVoidAsync("focusRename");
            }
            catch (JSDisconnectedException)
            {
                // The circuit is gone, and the tree went with it.
            }
        }
    }

    // The box's events draw only the box, so the tree draws itself, once the save is counted for the test helpers.
    private async Task SaveRenameAsync(string text, bool keepFocus)
    {
        if (_rename is not { } rename || _savingRename || !_nodes.TryGetValue(rename.Key, out var node))
        {
            return;
        }

        var loaded = false;
        await CountedAsync(async () =>
        {
            _savingRename = true;
            try
            {
                if (text != rename.Text)
                {
                    var asked = new TreeRename<TItem>(node.Item, text);
                    await OnRename.InvokeAsync(asked);
                    if (asked.Error is { } error)
                    {
                        _rename = rename with { Error = error };
                        Announcer.Polite(error);
                        return;
                    }
                }

                // The user may have started to rename another row meanwhile.
                if (ReferenceEquals(_rename, rename))
                {
                    _rename = null;
                }
            }
            finally
            {
                _savingRename = false;
            }

            if (text == rename.Text)
            {
                return;
            }

            Telemetry.Used(TelemetryName, "rename");
            // The app renames its item, often in place, so the rows are built again from the items.
            RebuildChanged();
            if (LoadChildren is not null && _nodes.TryGetValue(rename.Key, out var saved) && TextOf(saved) != text)
            {
                // The box goes before the rows load, so the user can work on meanwhile.
                StateHasChanged();
                if (keepFocus && _rename is null)
                {
                    await FocusScope.RememberFocusAsync(Modules, _tree);
                    await ScrollToAsync((TKey)rename.Key, focus: true);
                }

                loaded = await ReloadParentsAsync(keepFocus: false, saved.Parent);
            }

            Announcer.Polite(string.Format(CultureInfo.CurrentCulture,
                Labels.Renamed ?? Localizer[TbStrings.TreeViewRenamed], rename.Text,
                _nodes.TryGetValue(rename.Key, out var renamed) ? TextOf(renamed) : text));
        });
        StateHasChanged();
        if (keepFocus && _rename is null)
        {
            await FocusAfterLoadAsync((TKey)rename.Key, loaded);
        }
    }

    private async Task CancelRenameAsync()
    {
        if (_rename is not { } rename)
        {
            return;
        }

        _rename = null;
        StateHasChanged();
        await ScrollToAsync((TKey)rename.Key, focus: true);
    }

    private string RenameLabel(TreeNode<TItem> node) => string.Format(CultureInfo.CurrentCulture,
        Labels.Rename ?? Localizer[TbStrings.TreeViewRename], TextOf(node));

    // The row being renamed, its text when the box opened, and why the app last refused a name.
    private sealed record TreeRenaming(object Key, string Text, string? Error);

    // The row whose move menu last opened, and the move keys CanMove refuses there, or null until it answers.
    private sealed record MenuMoves(object Key, IReadOnlySet<string>? Refused);

    private void RenderItemRow(RenderTreeBuilder builder, TreeRow<TItem> row, int index, int? place, string? focusId)
    {
        var node = row.Node;
        builder.OpenComponent<TreeItemRow>(0);
        builder.SetKey(node.Key);
        var context = ContextOf(node);
        // Only the insert slots show a row's index and parent, so without them a row that moves down needn't draw again.
        (object, object?)? insertParent = InsertTemplate is not null && InsertParent(node) is { } parent
            ? (parent.Key, RowVersion?.Invoke(parent.Item)) : null;
        builder.AddComponentParameter(1, nameof(TreeItemRow.State), new TreeRowState(_rowsVersion,
            InsertTemplate is null ? 0 : index, insertParent,
            InsertTemplate is null ? 0 : InsertsVersion(index), place,
            Virtualize ? _inside[index] : null, node.Id == focusId, row.SetSize, row.Position,
            DrawsByVersion ? context with { Item = default! } : context, RowVersion?.Invoke(node.Item),
            Equals(_rename?.Key, node.Key) ? _rename : null, Equals(_menuMoves?.Key, node.Key) ? _menuMoves : null));
        builder.AddComponentParameter(2, nameof(TreeItemRow.ChildContent),
            (RenderFragment)(rowBuilder => RenderRow(rowBuilder, row, index, place, focusId)));
        builder.CloseComponent();
    }

    private TreeItemContext<TItem, TKey> ContextOf(TreeNode<TItem> node) => new(node.Item,
        HasValue(node) ? (TKey)node.Key : default!, node.Level,
        IsOpen(node), _selected.Contains(node.Key), Checkable ? _checkStates.GetValueOrDefault(node.Key) : false,
        node.HasChildren, _loads.ContainsKey(node.Key), _matches.Contains(node.Key));

    private string TextOf(TreeNode<TItem> node) =>
        (HasValue(node) ? ItemText?.Invoke(node.Item) : null) ?? _declared.GetValueOrDefault(node.Key)?.Text
        ?? (HasValue(node) ? node.Item?.ToString() : null) ?? "";

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        MoveGroups.Leave(_joinedGroup, this);
        _keepsPrerendered?.Dispose();
        _scrollAfterRender?.Done.TrySetResult();
        _scrolls.ForEach(scroll => scroll.Done.TrySetResult());
        foreach (var (load, _) in _loads.Values)
        {
            await load.CancelAsync();
        }

        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }

    private string LoadingLabel => Labels.Loading ?? Localizer[TbStrings.TreeViewLoading];
    private string LoadFailedLabel => Labels.LoadFailed ?? Localizer[TbStrings.TreeViewLoadFailed];
    private string RetryLabel => Labels.Retry ?? Localizer[TbStrings.TreeViewRetry];
    private string EmptyLabel => Labels.Empty ?? Localizer[TbStrings.TreeViewEmpty];
}

internal enum TreeRowKind
{
    Item,
    Loading,
    Failed,
}

// A row the tree shows: an item, or in place of an item's children, a loading or failed row.
internal readonly record struct TreeRow<TItem>(TreeNode<TItem> Node, int SetSize, int Position, TreeRowKind Kind)
{
    public bool IsItem => Kind == TreeRowKind.Item;
}

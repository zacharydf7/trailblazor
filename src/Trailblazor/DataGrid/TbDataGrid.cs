using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>Shows items as rows of a table, with sortable columns, paging and row selection. Give it
/// <see cref="Items"/> held in memory, or a <see cref="DataProvider"/> that loads a page at a time, and its columns as
/// <see cref="TbColumn{TItem, TValue}"/>s and <see cref="TbTemplateColumn{TItem}"/>s.</summary>
[CascadingTypeParameter(nameof(TItem))]
public partial class TbDataGrid<TItem> : IAsyncDisposable
{
    private readonly List<TbColumnBase<TItem>> _columns = [];
    private readonly List<object> _members = [];
    private List<TbColumnBase<TItem>> _arrangedColumns = [];
    private List<TbColumnBase<TItem>> _shownColumns = [];
    private readonly Dictionary<object, TItem> _selection = [];
    // While every matching row is selected: the selection the app was given, the keys unchecked since then, and the
    // filters, search and query it was made under.
    private GridSelection? _allMatching;
    private readonly HashSet<object> _except = [];
    private string? _allMatchingFor;
    private GridSelection? _allMatchingFromParent;
    private readonly Dictionary<object, ElementReference> _rowRefs = [];
    private readonly KeyIds _ids = new();
    private List<TItem> _rows = [];
    // Every row of Items that matches the filters, search and query, on any page.
    private List<TItem> _matchedItems = [];
    // The lines the grid draws, its rows and its groups' headings, each with its place among all the lines.
    private List<GridLine> _lines = [];
    // The index, among all rows, of the first row a virtualized grid's provider last loaded.
    private int _rowsStart;
    private Virtualize<GridLine>? _virtualize;
    private List<GridSort> _sorts = [];
    private List<GridFilter> _filters = [];
    private List<string> _groups = [];
    // The groups of Items are open down to this level, except those toggled since.
    private int _openGroupLevels = int.MaxValue;
    private readonly HashSet<GroupKey> _toggledGroups = [];
    // A tree grid's open rows, by key. While filters apply, a row with matches under it is open unless the user closed
    // it, and new filters open every such row again.
    private readonly Dictionary<object, TItem> _openParents = [];
    private IReadOnlyCollection<TItem>? _openParentsFromParent;
    private readonly HashSet<object> _closedWhileFiltered = [];
    private object? _closedWhileFilteredFor;
    // The tree rows that show open as the tree's lines were last built: on every page in memory, on this one from a
    // DataProvider.
    private readonly HashSet<object> _shownOpen = [];
    // Each tree row's parent, by key, so a row can be shown by opening the rows it's nested under.
    private readonly Dictionary<object, TItem> _parentOf = [];
    private readonly Dictionary<object, TItem> _treeItems = [];
    private int _treeVersion;
    // How many rows the filters leave; unlike _total, it doesn't count group headings.
    private int _matched;
    // The children LoadChildren has given, by their parent's key, and the loads still running.
    private readonly Dictionary<object, List<TItem>> _loadedChildren = [];
    private readonly Dictionary<object, (CancellationTokenSource Cancel, TaskCompletionSource Done)> _childLoads = [];

    // The top rows the provider returned for the page shown.
    private List<TItem> _providerRows = [];

    private int _total;

    // A provider that doesn't count its rows says only whether more follow each page, so the grid keeps the furthest
    // row it has reached and, once a page says none follow, the count. Both start again when the sorts or filters
    // change, or on a refresh.
    private bool _uncounted;
    private readonly UncountedReach _reach = new();
    private string? _countedFor;
    private int _page = 1;
    private int? _pageSize;
    private bool _loading;
    private bool _failed;
    private Exception? _failure;
    private string? _loaded;
    private CancellationTokenSource? _load;
    private IReadOnlyList<GridSort>? _sortsFromParent;
    private IReadOnlyList<GridFilter>? _filtersFromParent;
    // What was typed, spaces and all, so the field keeps them; the rows are matched with it trimmed.
    private string _searchText = "";
    private string? _searchFromParent;
    private IReadOnlyList<string>? _groupsFromParent;
    private int? _groupLevelsFromParent;
    private int? _pageFromParent;
    // The page asked for before the columns have joined, whose groups, filters and search decide how many pages there are.
    private int? _pageAsked;
    private int? _pageSizeFromParent;
    private GridState? _stateFromParent;
    private Dictionary<string, double> _widths = [];
    private List<string> _order = [];
    private List<string> _hidden = [];
    private Dictionary<string, ColumnPin> _pins = [];
    private Dictionary<string, object?> _totals = [];
    // Null until the provider has been asked.
    private string? _columnsAsked;
    private string? _focusColumnMenu;
    private bool _focusColumnChooser;
    private string? _measureColumn;
    private bool _measuring;
    // What chose a resize from a column's menu, until the script reports the new widths. A drag has none.
    private string? _resizedBy;
    private KeyResize? _keyResize;
    // A provider's first load waits for the columns, for their totals and for the types JSON filters need.
    private bool _showForColumns;
    private IReadOnlyCollection<TItem>? _selectedFromParent;
    // A Shift range runs from its anchor to where it has reached, on top of the selection it started with, so it can
    // shrink again.
    private object? _rangeAnchor;
    private List<TItem> _rangeBase = [];
    private List<object> _rangeBaseExcept = [];
    private TItem? _selectedItemFromParent;
    private (object Key, TaskCompletionSource Done)? _scrollAfterRender;
    private TaskCompletionSource? _nextRender;
    private readonly List<TaskCompletionSource> _drawing = [];
    private ElementReference _table;
    private ElementReference _body;
    private IJSObjectReference? _handle;
    // Completes once the script has attached, or the grid or its circuit is gone, for a ScrollToAsync called before then.
    private readonly TaskCompletionSource _attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IJSObjectReference? _reorder;
    private DotNetObjectReference<SortableEvents>? _moveEvents;
    private ItemMover<TItem>? _mover;
    private readonly MoveMenuChecks _menuChecks = new();
    private bool _reorderable;
    private bool _disposed;
    private bool _createdWaitingForReorder;
    private readonly ItemHandlers<TbColumnBase<TItem>, Func<MouseEventArgs, Task>> _sort;
    private readonly ItemHandlers<object, Func<RowClickEventArgs, Task>> _rowClick;
    private readonly ItemHandlers<object, Func<RowExtendEventArgs, Task>> _rowExtend;
    private readonly ItemHandlers<object, Func<Task>> _choose;
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _toggleDetail;
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _deleteRow;

    // Why the app last turned a delete down, shown above the rows until the next delete or refresh, or until its row
    // goes.
    private (object Key, string Message)? _deleteRefused;
    private readonly HashSet<object> _deleting = [];
    private readonly ItemHandlers<object, Func<MouseEventArgs, Task>> _toggleChildren;
    private readonly Dictionary<object, TItem> _expanded = [];
    private string ChangedId => field ??= $"tb-grid-changed-{ElementIds.For(Services).Next()}";
    private string DeletedId => field ??= $"tb-grid-deleted-{ElementIds.For(Services).Next()}";
    private string DetailPrefix => field ??= $"tb-grid-detail-{ElementIds.For(Services).Next()}";
    private IReadOnlyCollection<TItem>? _expandedFromParent;
    private readonly ItemHandlers<(object, TbColumnBase<TItem>), Func<Task>> _startEdit;
    private readonly ItemHandlers<GroupKey, Func<MouseEventArgs, Task>> _toggleGroup;
    private readonly ItemHandlers<TbColumnBase<TItem>, Func<KeyboardEventArgs, Task>> _applyOnEnter;
    private bool _columnsChanged;
    private ControlTelemetry? _telemetry;
    private int _columnVersion;
    private int _rowVersion;
    // Counts the changes the user made, such as a sort, filter, page, selection, row click, row move or batch save,
    // that the app has answered, done or refused, so a test can wait for its own.
    private int _answered;
    private object? _arrangedFor;
    private object? _rowOptions;
    private IEnumerable<TItem>? _itemsSeen;
    private int? _itemsCountSeen;
    private bool _warnedInPlace;

    /// <summary>Creates the data grid.</summary>
    public TbDataGrid()
    {
        _sort = new(column => args => AnsweredAsync(() => SortAsync(column, args)));
        // A click the row ignores, such as one on its checkbox that its own handler counts, isn't counted again.
        _rowClick = new(key => args => args.Ignored ? Task.CompletedTask
            : AnsweredAsync(() => OnRowAsync(key, item => OnRowClickedAsync(item, args))), byValue: true);
        _rowExtend = new(key => args => AnsweredAsync(() => OnRowAsync(key, item => OnRowExtendedAsync(item, args))),
            byValue: true);
        _choose = new(key => () => AnsweredAsync(() => OnRowAsync(key, ChooseAsync)), byValue: true);
        _toggleDetail = new(key => args => AnsweredAsync(() => OnRowAsync(key, item => ToggleDetailAsync(item, args))),
            byValue: true);
        _deleteRow = new(key => args => AnsweredAsync(() => IsAdded(key) ? RemoveAddedAsync(key, args)
            : OnRowAsync(key, item => !CanDeleteRow(item) ? Task.CompletedTask
                : EditMode == GridEditMode.Batch ? ToggleDeletedAsync(item, args) : DeleteRowAsync(item, args))),
            byValue: true);
        _toggleChildren = new(key => args => AnsweredAsync(() => OnRowAsync(key,
            item => ToggleChildrenAsync(item, args))), byValue: true);
        _startEdit = new(cell => () => StartEditAsync(cell.Item1, cell.Item2));
        _toggleGroup = new(key => args => AnsweredAsync(() => ToggleGroupAsync(key, args)), byValue: true);
        _applyOnEnter = new(column => args => ApplyOnEnterAsync(column, args));
    }

    /// <summary>The rows, held in memory. The grid filters, sorts and pages them itself, again when this is a new
    /// collection; call <see cref="RefreshAsync()"/> after changing the same collection or its items in place.
    /// </summary>
    [Parameter]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Loads the rows a page at a time, filtered and sorted as asked, in place of <see cref="Items"/>. A new
    /// request cancels the last one. Call <see cref="RefreshAsync()"/> to load again, or
    /// <see cref="RefreshAsync(int)"/> with page 1 after the page changes a filter of its own.</summary>
    [Parameter]
    public Func<GridRequest, CancellationToken, Task<GridResult<TItem>>>? DataProvider { get; set; }

    /// <summary>The columns, as <see cref="TbColumn{TItem, TValue}"/>s and <see cref="TbTemplateColumn{TItem}"/>s.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Gives each item a key that stays the same across loads, such as its id, so the selection and a batch's
    /// changes follow the item.
    /// Defaults to the item itself, which suits items compared by value, such as records; each row's key must differ.
    /// For objects that have no id and aren't loaded again, <see cref="ReferenceKey.Of"/> gives each its own key. Two
    /// rows of <see cref="Items"/> with the same key throw an error, and two rows that loaded with the same key count as
    /// a failed load.
    /// A row's <c>data-key</c> is the key's text when it is a string, number, date or other formattable value, and a
    /// made-up id such as <c>key-3</c> otherwise, or when that text is empty or another key already has it.</summary>
    [Parameter]
    public Func<TItem, object>? KeySelector { get; set; }

    /// <summary>Names the table for screen readers. A <see cref="MoveGroup"/> requires it, and it then also names the
    /// grid in the other lists' menus and in what is read out after a move to it.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>How many rows can be selected. Defaults to <see cref="SelectionMode.None"/>, since a grid's rows are
    /// read more often than chosen; a tree view defaults to one.</summary>
    [Parameter]
    public SelectionMode SelectionMode { get; set; }

    /// <summary>The selected items. Bind it with <c>@bind-SelectedItems</c>.</summary>
    [Parameter]
    public IReadOnlyCollection<TItem>? SelectedItems { get; set; }

    /// <summary>Raised when the selection changes.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TItem>> SelectedItemsChanged { get; set; }

    /// <summary>The selected item of a <see cref="SelectionMode.Single"/> grid. Bind it with
    /// <c>@bind-SelectedItem</c>.</summary>
    [Parameter]
    public TItem? SelectedItem { get; set; }

    /// <summary>Raised when the selected item changes.</summary>
    [Parameter]
    public EventCallback<TItem?> SelectedItemChanged { get; set; }

    /// <summary>In a <see cref="SelectionMode.Multiple"/> grid with a <see cref="DataProvider"/>, every row that
    /// matches the filters, search and <see cref="Query"/>, on every page and loaded or not, less those the user
    /// unchecked since then; null
    /// while the selection is just <see cref="SelectedItems"/>. Bind it with <c>@bind-AllMatching</c>, and the header's
    /// checkbox and Ctrl+A select every matching row this way, in a virtualized grid too, and
    /// <see cref="SelectedItems"/> stays empty until that selection is cleared. A new filter, search or query clears it
    /// too, as does hiding or showing a <see cref="TbColumnBase{TItem}.Filterable"/> column during a search. Set it only
    /// to a selection made under the grid's current filters, search and query, such as one the grid gave. Setting
    /// it replaces <see cref="SelectedItems"/>, and setting a <see cref="SelectedItems"/> that isn't empty replaces it;
    /// either way the grid raises the replaced one's callback, <see cref="SelectedItemsChanged"/> with no items or
    /// <see cref="AllMatchingChanged"/> with null. A tree grid doesn't use it. With <see cref="Items"/>, set
    /// <see cref="SelectAllPages"/> instead.</summary>
    [Parameter]
    public GridSelection? AllMatching { get; set; }

    /// <summary>Raised when the user selects every matching row, unchecks or checks a row while they're selected, or
    /// clears them, and with null when a new filter, search or query, or a column hidden or shown during a search,
    /// clears them.</summary>
    [Parameter]
    public EventCallback<GridSelection?> AllMatchingChanged { get; set; }

    /// <summary>In a <see cref="SelectionMode.Multiple"/> grid with <see cref="Items"/>, makes the header's checkbox and
    /// Ctrl+A select every row that matches the filters, search and <see cref="Query"/> into
    /// <see cref="SelectedItems"/>, on every page, in closed groups and under a tree grid's closed rows, except children
    /// <see cref="LoadChildren"/> hasn't loaded yet. Without it, they select the rows on the page. With a <see cref="DataProvider"/>, whose rows aren't all loaded, bind
    /// <see cref="AllMatching"/> instead.</summary>
    [Parameter]
    public bool SelectAllPages { get; set; }

    /// <summary>Which rows the user can select; without it, all of them. The checkbox of a row that can't be selected
    /// is disabled, and the header's checkbox, Ctrl+A and a range pass over it. The app can still put it in
    /// <see cref="SelectedItems"/>, where the user can't take it out. With <see cref="AllMatching"/>, the request says
    /// nothing of this rule and <see cref="GridSelection.Count"/> counts such rows too, so apply it to the query that
    /// runs the request. It runs as each row renders and over every row the header's checkbox selects, so keep it
    /// fast.</summary>
    [Parameter]
    public Func<TItem, bool>? RowSelectable { get; set; }

    /// <summary>Lets a click on a row select it, or in a <see cref="SelectionMode.Multiple"/> grid select or
    /// unselect it. Defaults to true.</summary>
    [Parameter]
    public bool RowClickSelects { get; set; } = true;

    /// <summary>Selects each row that focus comes into, by Tab, a click on a field, button or link in it, or the
    /// arrows of cell navigation, so the selected row is always the one being worked in. Applies to
    /// <see cref="SelectionMode.Single"/>.</summary>
    [Parameter]
    public bool SelectionFollowsFocus { get; set; }

    /// <summary>Raised when a row is clicked anywhere but on a button, link or field in it. With cell navigation, which
    /// <see cref="CellNavigation"/> or an editable column turns on, Enter on a cell with nothing to go into raises it too.
    /// Without it, only a pointer can click a row, so give anything this does a button in a cell too.</summary>
    [Parameter]
    public EventCallback<TItem> OnRowClick { get; set; }

    /// <summary>Names a row's selection box for screen readers, as "Select" and this. Defaults to the first column's
    /// text. A row whose label changes draws again, even when it reads from outside the item.</summary>
    [Parameter]
    public Func<TItem, string>? RowLabel { get; set; }

    /// <summary>A value that changes whenever an item changes in place, such as <c>item => item.UpdatedAt</c> for a
    /// tracked database entity. When the parent renders again, a row whose version changed draws again, and if any
    /// version changed, in-memory rows (a tree grid's children too) sort, filter and page again, with no
    /// <see cref="RefreshAsync()"/>. The grid reads every item's version on each render.</summary>
    [Parameter]
    public Func<TItem, object?>? RowVersion { get; set; }

    /// <summary>A value from the page that a <see cref="TbColumnBase{TItem}.CellTemplate"/> or another row function
    /// reads, such as <c>_canCancel</c>. Rows don't draw again just because the parent renders; when this value
    /// changes, compared with <c>Equals</c>, every row draws again, as <see cref="RenderRows"/> does.</summary>
    [Parameter]
    public object? RowsVersion { get; set; }

    /// <summary>What a group's heading shows inside its toggle button, in place of the group's name and row count, such
    /// as the name with its totals beside it. It's inside the button, so it holds text, not controls; put actions
    /// beside the grid instead. The button is named by what the template shows, so include the group's name.</summary>
    [Parameter]
    public RenderFragment<GridGroupContext>? GroupTemplate { get; set; }

    /// <summary>Extra CSS classes for a row. A row whose classes change draws again, even when they come from outside
    /// the item, such as which row is current. A class that shades the row should also set
    /// <c>--_tb-data-grid-row-shade</c> to that color, so the row's pinned cells, which paint a background of their own,
    /// take the shade too.</summary>
    [Parameter]
    public Func<TItem, string?>? RowClass { get; set; }

    /// <summary>Extra attributes for a row, such as an <c>id</c> a test finds it by. Any attribute the grid sets
    /// itself wins, such as its ARIA attributes, <c>data-*</c> hooks and <c>class</c>; use <see cref="RowClass"/> to
    /// add classes. A row whose attributes change draws again.</summary>
    [Parameter]
    public Func<TItem, IReadOnlyDictionary<string, object>?>? RowAttributes { get; set; }

    /// <summary>Rows pinned above the rows of items, under the headers, such as a target or budget line. In a grid with
    /// a <see cref="Height"/> or <see cref="Fill"/>, they stay in view while the rows scroll. They show on every page,
    /// in this order, and don't sort, filter, group, page or count with the rows, or add to the totals. Each cell shows
    /// its column's text or <see cref="TbColumnBase{TItem}.CellTemplate"/>. <see cref="RowClass"/> applies, but
    /// <see cref="RowAttributes"/> and <see cref="Classes"/> don't. They can't be selected, edited, deleted, moved,
    /// clicked or pasted into. A range of cells leaves them out, and so do exports unless <see cref="ExportPinnedRows"/>
    /// is set. With cell navigation, the arrow keys reach them like any other row.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? PinnedTopItems { get; set; }

    /// <summary>Rows pinned below the rows of items, above the totals row, such as a budget line. They work as
    /// <see cref="PinnedTopItems"/> do, and stay in view below the rows while the rows scroll.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? PinnedBottomItems { get; set; }

    /// <summary>Finds the item of the row a <see cref="TbContextMenu"/> around the grid opened on: each row carries its
    /// key as <c>data-context-key</c>, so pass the menu's <see cref="ContextMenuContext.Key"/>. A row added to a grid
    /// that edits in batches counts too. Returns false when the menu opened outside the rows, on the row being added
    /// in place, or on a row that's gone.</summary>
    public bool TryGetItem(string? contextKey, [MaybeNullWhen(false)] out TItem item)
    {
        var at = contextKey is null ? -1 : _rows.FindIndex(row => IdOf(row) == contextKey);
        if (at >= 0)
        {
            item = _rows[at];
            return true;
        }

        foreach (var (key, added) in _added)
        {
            if (_ids.IdOf(key) == contextKey)
            {
                item = added;
                return true;
            }
        }

        item = default;
        return false;
    }

    /// <summary>Extra CSS classes for the grid's inner parts.</summary>
    [Parameter]
    public DataGridClasses? Classes { get; set; }

    /// <summary>The columns the rows sort by, in order. Bind it with <c>@bind-Sorts</c> to sort from code or to save
    /// it.</summary>
    [Parameter]
    public IReadOnlyList<GridSort>? Sorts { get; set; }

    /// <summary>Raised when the user sorts the rows.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<GridSort>> SortsChanged { get; set; }

    /// <summary>The conditions rows must meet to show, joined as <see cref="GridFilter"/> says, which the user sets in
    /// the filter row or filter menu of each <see cref="TbColumnBase{TItem}.Filterable"/> column. Bind it with
    /// <c>@bind-Filters</c> to filter from code or to save it. A <see cref="DataProvider"/> gets them in its
    /// <see cref="GridRequest"/>.</summary>
    [Parameter]
    public IReadOnlyList<GridFilter>? Filters { get; set; }

    /// <summary>Raised when the user changes a filter.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<GridFilter>> FiltersChanged { get; set; }

    /// <summary>Text a row must hold in the shown text of any shown <see cref="TbColumnBase{TItem}.Filterable"/> column
    /// to show, ignoring case, accents and the spaces around it. It applies on top of <see cref="Filters"/>. The user
    /// types it in the search field <see cref="ShowSearch"/> adds; bind it with <c>@bind-SearchText</c> to search from
    /// code or from a field of your own. A <see cref="DataProvider"/> gets it, trimmed, as
    /// <see cref="GridRequest.Search"/>.</summary>
    [Parameter]
    public string? SearchText { get; set; }

    /// <summary>Raised with the search text as the user typed it when the search changes, or null when the field is
    /// cleared.</summary>
    [Parameter]
    public EventCallback<string?> SearchTextChanged { get; set; }

    /// <summary>A query rows must also match to show, such as a <see cref="TbQueryBuilder"/>'s, on top of
    /// <see cref="Filters"/> and <see cref="SearchText"/>, with its groups, joins and Not. Each condition's
    /// <see cref="GridFilter.Column"/> names a column by its <see cref="TbColumnBase{TItem}.Id"/>, which for a
    /// <see cref="TbColumn{TItem, TValue}.Field"/> column is its path from the item, such as <c>Region</c>, as
    /// <see cref="QueryField.For{T}"/> names the fields. The condition compares the column's value, or its
    /// <see cref="TbColumnBase{TItem}.FilterBy"/> value, as the column's own filters do, whether or not the column is
    /// <see cref="TbColumnBase{TItem}.Filterable"/>. A condition on a column
    /// that isn't there, or still waiting for its value, is left out. A <see cref="DataProvider"/> gets it as
    /// <see cref="GridRequest.Query"/>, and <see cref="State"/> keeps it.</summary>
    [Parameter]
    public QueryGroup? Query { get; set; }

    /// <summary>Adds a search field to the bar above the rows, which searches once typing pauses for 300 ms, or at once
    /// on Enter. See <see cref="SearchText"/>.</summary>
    [Parameter]
    public bool ShowSearch { get; set; }

    /// <summary>Where the <see cref="TbColumnBase{TItem}.Filterable"/> columns' filters are: a row under the headers,
    /// the default, or a menu on each header.</summary>
    [Parameter]
    public GridFilterMode FilterMode { get; set; }

    /// <summary>The columns the rows are grouped by, outermost first, named by their
    /// <see cref="TbColumnBase{TItem}.Id"/>s. The user picks them, in order, from the "Group by" list of
    /// <see cref="TbColumnBase{TItem}.Groupable"/> columns; bind it with <c>@bind-Groups</c> to group from code or to
    /// save it. Groups sort by their values, in the column's own direction when it is sorted, and each starts with a
    /// heading that shows its row count and opens or closes the group. With a <see cref="DataProvider"/>, the provider
    /// groups the rows, as <see cref="GridRequest.Groups"/> says, and its groups start closed and load as they open.
    /// With <see cref="Virtualize"/>, the grid draws the headings and the open groups' rows as they scroll into view,
    /// and with a <see cref="PageSize"/> the headings count among a page's rows.</summary>
    [Parameter]
    public IReadOnlyList<string>? Groups { get; set; }

    /// <summary>Raised when the user changes which columns group the rows.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<string>> GroupsChanged { get; set; }

    /// <summary>How many levels of groups start open, counted from the outermost: 0 starts with every group closed, and
    /// 1 opens only the outermost groups. Without it, every group starts open. A new grouping, or a change to this, puts
    /// every group back to how it starts. The grid throws when this is set with a <see cref="DataProvider"/>, whose
    /// groups always start closed.</summary>
    [Parameter]
    public int? ExpandedGroupLevels { get; set; }

    /// <summary>Adds a row under each open group with that group's totals, on the columns with an
    /// <see cref="TbColumnBase{TItem}.Aggregate"/>, <see cref="TbColumnBase{TItem}.AggregateBy"/> or
    /// <see cref="TbColumnBase{TItem}.FooterTemplate"/>, as the totals row under the grid does for every row. With a
    /// <see cref="DataProvider"/>, each group's totals are its <see cref="GridGroup.Totals"/>. With a
    /// <see cref="PageSize"/> these rows count among a page's rows, as the headings do.</summary>
    [Parameter]
    public bool GroupTotals { get; set; }

    /// <summary>Content shown in a row of its own under a row whose details are open, such as a grid of that row's
    /// orders. Each row then starts with a button that opens and closes its details. A grid that virtualizes its rows
    /// can't show details; open each row's details in a <see cref="TbDrawer"/> instead, as the data grid page's
    /// "Details of virtual rows" example does.</summary>
    [Parameter]
    public RenderFragment<TItem>? DetailTemplate { get; set; }

    /// <summary>Keeps one row's details open at a time, so opening another row's closes the first.</summary>
    [Parameter]
    public bool SingleDetail { get; set; }

    /// <summary>The items whose details are open. Bind it with <c>@bind-ExpandedItems</c> to open or close them from
    /// code and hear when the user does.</summary>
    [Parameter]
    public IReadOnlyCollection<TItem>? ExpandedItems { get; set; }

    /// <summary>Raised when the user opens or closes a row's details.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TItem>> ExpandedItemsChanged { get; set; }

    /// <summary>Gives a row's child rows, which makes the grid a tree grid: <see cref="Items"/> are the top rows, and a
    /// row with children starts its first column with a button that shows or hides them. Rows sort among their
    /// siblings, and filters show the rows that match along with the rows they're nested under, opened to show them.
    /// A tree grid with a ChildrenSelector takes its rows from <see cref="Items"/>, and can't group or page them; its
    /// rows move with <see cref="OnTreeMove"/>. For top rows from a <see cref="DataProvider"/>, use
    /// <see cref="LoadChildren"/>.</summary>
    [Parameter]
    public Func<TItem, IEnumerable<TItem>?>? ChildrenSelector { get; set; }

    /// <summary>Loads a row's child rows the first time it opens, for children that come from a server. Like
    /// <see cref="ChildrenSelector"/>, it makes the grid a tree grid. The token is canceled if the row closes first. A
    /// load that fails is announced and raised on <see cref="OnLoadFailed"/>, and the row closes, so opening it tries
    /// again. Children stay loaded for as long as the grid is on the page, even with new <see cref="Items"/>, and
    /// <see cref="ReloadChildrenAsync"/> loads them again. A child that later loads under another row leaves this one.
    /// If one turns up as a top row instead, this row closes and loads its children again when it next opens. Without
    /// a <see cref="DataProvider"/>, filters match the rows loaded so far. With one, the provider sorts and filters
    /// the top rows and gives them a page at a time, or, with <see cref="Virtualize"/>, all at once; filters leave the
    /// children as they loaded, and the children sort among their siblings. Set this or
    /// <see cref="ChildrenSelector"/>, not both.</summary>
    [Parameter]
    public Func<TItem, CancellationToken, Task<IEnumerable<TItem>>>? LoadChildren { get; set; }

    /// <summary>Whether a row has child rows to load, so its button shows before they load. Defaults to true for every
    /// row when <see cref="LoadChildren"/> is set.</summary>
    [Parameter]
    public Func<TItem, bool>? HasChildren { get; set; }

    /// <summary>The rows of a tree grid whose children show; every row starts closed. Bind it with
    /// <c>@bind-ExpandedParents</c> to open or close rows from code and hear when the user does.</summary>
    [Parameter]
    public IReadOnlyCollection<TItem>? ExpandedParents { get; set; }

    /// <summary>Raised when the user opens or closes a tree grid's row, <see cref="ScrollToAsync"/> opens rows to
    /// show one, or a row closes because its <see cref="LoadChildren"/> failed. Rows opened or closed while filters
    /// apply stay that way only until the filters change, so they don't raise it.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TItem>> ExpandedParentsChanged { get; set; }

    /// <summary>How many rows a page holds. Null, the default, shows every row with no pages.</summary>
    [Parameter]
    public int? PageSize { get; set; }

    /// <summary>Raised when the user picks another page size.</summary>
    [Parameter]
    public EventCallback<int?> PageSizeChanged { get; set; }

    /// <summary>The page sizes the user can pick from, beside the pages.</summary>
    [Parameter]
    public IReadOnlyList<int>? PageSizes { get; set; }

    /// <summary>Adds buttons for the first and last page to the pager, for grids with many pages.</summary>
    [Parameter]
    public bool ShowFirstLast { get; set; }

    /// <summary>The current page, from 1. Bind it with <c>@bind-Page</c>.</summary>
    [Parameter]
    public int Page { get; set; } = 1;

    /// <summary>Raised when the page changes.</summary>
    [Parameter]
    public EventCallback<int> PageChanged { get; set; }

    /// <summary>The rows' sorts, filters, groups, page and page size, and the column widths, order, hidden columns
    /// and pins, in one value. Bind it with <c>@bind-State</c> to save how the user has arranged the grid, such as
    /// to local storage as JSON, and to restore it later; a state set here replaces all of them. A virtualized grid
    /// has no pages, so it ignores the state's page and page size.</summary>
    [Parameter]
    public GridState? State { get; set; }

    /// <summary>Builds the address for a grid state, such as the page's address with <see
    /// cref="GridState.ToQueryParameters"/> in its query, and turns the sort headers and the pager into links to the
    /// state each one leads to; picking a page size, a new search, or a sort from a column's menu goes to its address
    /// too. Sorting and paging then work in static
    /// SSR, and the grid's place can be shared and survives a reload; read it back with <see
    /// cref="GridState.FromQuery"/> and pass its sorts, search, page and page size to the grid, such as
    /// <c>PageSize="state.PageSize ?? 20"</c>, since a null page size turns paging off. A sort link sorts by its column
    /// alone, since a Shift- or Ctrl-click opens a link in a new window or tab rather than adding a sort.</summary>
    [Parameter]
    public Func<GridState, string>? StateHref { get; set; }

    /// <summary>Raised when the user sorts, filters, groups or pages the rows, picks another page size, or resizes,
    /// moves, hides or pins a column, and when the grid goes to its last page because the one it was on is
    /// gone.</summary>
    [Parameter]
    public EventCallback<GridState> StateChanged { get; set; }

    /// <summary>Lets the user resize the columns: by dragging a header's edge, by double-clicking it to fit the column
    /// to its content, or from its column menu, which the keys and a single click or tap reach. The first resize fixes
    /// every column at the width it has, so the others don't move; the widths are kept in <see cref="State"/>. A column
    /// opts out with <see cref="TbColumnBase{TItem}.Resizable"/>.</summary>
    [Parameter]
    public bool ResizableColumns { get; set; }

    /// <summary>Lets the user move the columns: by dragging a header past another, or from its column menu, which the
    /// keys and a single click or tap reach. A pinned column moves only among the columns pinned to its side. The order
    /// is kept in <see cref="State"/>.</summary>
    [Parameter]
    public bool ReorderableColumns { get; set; }

    /// <summary>Lets the user hide and show columns from a Columns menu above the grid, which lists every column, and
    /// hide one from its own menu. At least one column always shows, and a column with
    /// <see cref="TbColumnBase{TItem}.Hideable"/> off can't be hidden. The hidden columns are kept in
    /// <see cref="State"/>.</summary>
    [Parameter]
    public bool HideableColumns { get; set; }

    /// <summary>Lets the user pin a column to the start or end of the row, or unpin it, from the column's menu,
    /// overriding the column's own <see cref="TbColumnBase{TItem}.Pinned"/>. The pins are kept in <see cref="State"/>.
    /// </summary>
    [Parameter]
    public bool PinnableColumns { get; set; }

    /// <summary>Shades every other row.</summary>
    [Parameter]
    public bool Striped { get; set; }

    /// <summary>Which lines the grid draws between its cells. Defaults to <see cref="GridLines.Horizontal"/>.
    /// </summary>
    [Parameter]
    public GridLines GridLines { get; set; }

    /// <summary>Shows each row as a card of its cells while the grid is narrower than this breakpoint's width, such as
    /// 640px for <see cref="Breakpoint.Sm"/>; <see cref="Breakpoint.Xs"/> never stacks. Each cell shows its column's
    /// heading above its value, and the headers wrap in a row above the cards, where they still sort and open their
    /// menus. The grid measures its own width, so it stacks in a narrow panel or dialog too, and it takes its
    /// container's width rather than its columns' width. Not available with <see cref="Virtualize"/> or
    /// <see cref="VirtualizeColumns"/>.</summary>
    [Parameter]
    public Breakpoint? StackBelow { get; set; }

    private bool Stacks => StackBelow > Breakpoint.Xs;

    private string? StackLabel(TbColumnBase<TItem> column) => Stacks ? column.Heading : null;

    /// <summary>How tall the rows are. <see cref="Size.Small"/> fits more rows. Defaults to <see cref="Size.Medium"/>.
    /// </summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>The tallest the rows grow before they scroll, as CSS, such as <c>"24rem"</c>; the header stays in view
    /// above them. Fewer rows take less. To fill a container instead, use <see cref="Fill"/>.</summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>Makes the grid as tall as its container, which needs a height of its own, as a full or maximized
    /// dialog's body has. The rows scroll in the room the toolbar and pager leave, under a header that stays in view.
    /// In a short container, the grid keeps room for its header and three rows, and a container that scrolls, such as
    /// a dialog's body, scrolls instead; <c>--tb-data-grid-fill-min-rows</c> sets how many rows it keeps.</summary>
    [Parameter]
    public bool Fill { get; set; }

    /// <summary>Draws only the rows scrolled into view, and a few around them, instead of pages, so the grid can hold
    /// thousands of rows. It needs a <see cref="Height"/> or <see cref="Fill"/> for the rows to scroll in, and can't
    /// have a <see cref="PageSize"/>. With a <see cref="DataProvider"/>, rows load as they scroll into view, or, with
    /// <see cref="Groups"/>, as their group opens, and the header has no box that selects every row, since most of
    /// them aren't loaded; bind <see cref="AllMatching"/> to get one that selects every matching row. With a
    /// <see cref="DataProvider"/> and <see cref="LoadChildren"/>, every top row loads at once, each row's children
    /// load as it opens, and the header does have the box, which selects the rows shown.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>Makes the grid an ARIA grid that Tab reaches once: the arrow keys move between its cells, Home and End
    /// to a row's ends, Ctrl+Home and Ctrl+End to its first and last cells, and Page Up and Page Down by a screenful. A
    /// cell holding just a button, link, checkbox or radio button hands focus to it, unless it is a menu's button or a
    /// row's move handle, which use the arrow keys themselves. Enter or F2 moves into any other cell's fields, Tab
    /// cycles through them and Escape comes back out. Enter on a cell with nothing to go into clicks its row. Space
    /// selects or unselects the row of the cell in focus.
    /// </summary>
    [Parameter]
    public bool CellNavigation { get; set; }

    /// <summary>Raised with each edit the user saves in a <see cref="TbColumn{TItem, TValue}.Editable"/> column, once
    /// its checks pass; apply it to the item, or save it, and the grid shows the rows again. An edit that changed
    /// nothing closes without checks and doesn't raise this. Without a handler, an edit is set on the item when the
    /// column's field is a property or field the grid can set.</summary>
    [Parameter]
    public EventCallback<GridCellEdit<TItem>> OnCellEdit { get; set; }

    /// <summary>What one edit covers: a cell, the default, or in <see cref="GridEditMode.Row"/> every
    /// <see cref="TbColumn{TItem, TValue}.Editable"/> cell of a row, where Enter saves the row, Escape cancels it, Tab
    /// moves between its fields and Save and Cancel buttons, and leaving the row saves it. In
    /// <see cref="GridEditMode.Batch"/>, cells are edited as in the default, and each edit is kept as a change until
    /// the user saves or discards them all; Ctrl+V on a cell pastes cells there too, such as rows copied from a
    /// spreadsheet, each kept as a change. In <see cref="GridEditMode.Form"/>, a row's edit covers every editable cell
    /// as in <see cref="GridEditMode.Row"/>, but opens in a dialog with a field for each, labeled with its column's
    /// heading.</summary>
    [Parameter]
    public GridEditMode EditMode { get; set; }

    /// <summary>Which rows the user can edit; without it, all of them. The cells of a row it returns false for, such as
    /// a posted invoice's, open no edit, Tab passes over them as it moves from one edit to the next, and a paste or a
    /// fill leaves them as they are. A row the user has added and not yet saved can always be edited. It runs as each row renders,
    /// so keep it fast.</summary>
    [Parameter]
    public Func<TItem, bool>? RowEditable { get; set; }

    /// <summary>Raised with each row the user saves when <see cref="EditMode"/> is <see cref="GridEditMode.Row"/> or
    /// <see cref="GridEditMode.Form"/>, once every cell's checks pass; apply it to the item, or save it, and the grid
    /// shows the rows again. A row with nothing changed closes without checks and doesn't raise this. Without a
    /// handler, each value is set on the item when its column's field is a property or field the grid can set.</summary>
    [Parameter]
    public EventCallback<GridRowEdit<TItem>> OnRowEdit { get; set; }

    /// <summary>Raised when the user deletes a row, with the Delete button in a column at the row's start or, with
    /// cell navigation, the Delete key on one of its cells; remove the item, and the grid shows the rows again. For a
    /// row that <see cref="LoadChildren"/> gave, it then loads the parent's children again. A handler that sets the
    /// delete's <see cref="GridRowDelete{TItem}.Error"/> keeps the row, and the grid shows why above the rows and
    /// reads it out; one that keeps the row without an error, as after the user said no to a confirmation, deleted
    /// nothing. A grid whose <see cref="EditMode"/> is <see cref="GridEditMode.Batch"/> deletes rows with
    /// <see cref="Deletable"/> instead.</summary>
    [Parameter]
    public EventCallback<GridRowDelete<TItem>> OnRowDelete { get; set; }

    /// <summary>Gives each row of a grid whose <see cref="EditMode"/> is <see cref="GridEditMode.Batch"/> a Delete
    /// button; with cell navigation, the Delete key on one of its cells presses it too. It marks the row deleted until
    /// the user saves or discards the changes, and pressing it again restores the row. While marked, the row's cells
    /// can't be edited. <see cref="OnBatchSave"/> gets the deleted items in <see cref="GridBatchEdit{TItem}.Deleted"/>,
    /// so the grid needs one. Other grids delete rows at once with <see cref="OnRowDelete"/>.</summary>
    [Parameter]
    public bool Deletable { get; set; }

    /// <summary>Which rows the user can delete with <see cref="OnRowDelete"/> or <see cref="Deletable"/>; without it,
    /// all of them. A row it returns false for has no Delete button, and the Delete key does nothing there. In a
    /// grid that edits in batches, a row already marked deleted keeps its button, which restores it, and so does a row
    /// added and not yet saved, whose button removes it. It runs as each row renders, so keep it fast.</summary>
    [Parameter]
    public Func<TItem, bool>? RowDeletable { get; set; }

    /// <summary>Makes the item for a row the user adds, such as one with its defaults set. With <see cref="OnRowAdd"/>,
    /// a grid whose <see cref="EditMode"/> is <see cref="GridEditMode.Row"/> or <see cref="GridEditMode.Form"/> offers
    /// an Add row button, and so does one whose <see cref="EditMode"/> is <see cref="GridEditMode.Batch"/> with an <see
    /// cref="OnBatchSave"/>. There, each press adds a row at the top with its first editable cell open, and the row is
    /// kept as a change until the changes are saved or discarded; its Delete button, with <see cref="Deletable"/>,
    /// removes it. Saving checks the cells of an added row the user never opened, too. <see cref="OnBatchSave"/> gets
    /// the new items in <see cref="GridBatchEdit{TItem}.Added"/>.</summary>
    [Parameter]
    public Func<TItem>? NewItem { get; set; }

    /// <summary>Raised with the row the user adds, once every cell's checks pass, in a grid whose
    /// <see cref="EditMode"/> is <see cref="GridEditMode.Row"/> or <see cref="GridEditMode.Form"/> and that has a
    /// <see cref="NewItem"/>. The Add row button above the rows opens a new row that edits every
    /// <see cref="TbColumn{TItem, TValue}.Editable"/> cell, at the top of the rows or, in
    /// <see cref="GridEditMode.Form"/>, in the form, and saves and cancels as a row's edit does, except that a new row
    /// at the top is dropped when focus leaves it before anything is typed.
    /// The edit's item is the new item, with each value set on it whose column's field the grid can set; add it, or
    /// save it, and the grid shows the rows again. With <see cref="Items"/>, saving with Enter or Save also takes the
    /// grid to the row's page and opens its group, or moves focus to the Add row button when the filters, the search or
    /// the query hide the row, unless the user goes on to something else before the rows show again. A handler that
    /// sets the edit's
    /// <see cref="GridRowEdit{TItem}.Error"/> keeps the new row open and shows why. A grid that shows no editable
    /// column offers no Add row button; one that virtualizes its rows keeps the new row in view under the header until
    /// it's saved.</summary>
    [Parameter]
    public EventCallback<GridRowEdit<TItem>> OnRowAdd { get; set; }

    /// <summary>Raised with every change, every row marked deleted with <see cref="Deletable"/>, and every row added
    /// with <see cref="NewItem"/>, when the user saves the changes of a grid whose <see cref="EditMode"/> is
    /// <see cref="GridEditMode.Batch"/>; apply them to the items, or save them, and the grid shows the rows again.
    /// Without it, each value is set on its item when its column's field is a property or field the grid can set.
    /// A change holds the item it was made on, so if the rows can reload before a save, set <see cref="KeySelector"/>
    /// and look the item up by its key.</summary>
    [Parameter]
    public EventCallback<GridBatchEdit<TItem>> OnBatchSave { get; set; }

    /// <summary>Whether a <see cref="GridEditMode.Batch"/> grid holds changes not yet saved, such as to ask before the
    /// user leaves the page.</summary>
    public bool HasChanges => _changes.Count > 0 || _deleted.Count > 0 || _added.Count > 0;

    /// <summary>Shows the rows as loading, such as while the page fetches <see cref="Items"/>: a message while there
    /// are no rows yet, and a bar under the header while rows already shown reload. A grid with a
    /// <see cref="DataProvider"/> shows its own loading state, so it doesn't need this.</summary>
    [Parameter]
    public bool Loading { get; set; }

    private string LoadingLabel => Labels.Loading ?? Localizer[TbStrings.DataGridLoading];

    /// <summary>Shown instead of the rows when there are none.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>Content such as skeleton rows, shown in place of the loading message while there are no rows yet. It is
    /// hidden from screen readers, which still read the message.</summary>
    [Parameter]
    public RenderFragment? LoadingContent { get; set; }

    /// <summary>Shown in place of the message "Couldn't load the rows." and its Retry button when the
    /// <see cref="DataProvider"/> fails, given the exception and a way to retry. The failure is still announced with
    /// that message, so set <see cref="DataGridLabels.LoadFailed"/> to match.</summary>
    [Parameter]
    public RenderFragment<GridLoadFailure>? FailedContent { get; set; }

    /// <summary>Your own content, such as the grid's title or buttons, at the start of the bar above the rows, before
    /// the built-in controls. The bar shows whenever this or a built-in control is there.</summary>
    [Parameter]
    public RenderFragment? ToolbarContent { get; set; }

    /// <summary>Raised when the <see cref="DataProvider"/> fails, whether it's loading the rows or an export, and
    /// when <see cref="LoadChildren"/> fails. Rows that load with the same key count as a failure too. After a failed
    /// load of the rows, the grid offers to try again; after a failed load of a row's children, the row closes. An
    /// export that fails for another reason, such as a column's field throwing while the file is built, doesn't raise
    /// this. Every failure is also logged as a warning, and counted in <c>trailblazor.control.failed</c> when the grid
    /// has a <see cref="TelemetryName"/>: as <c>load</c>, or as <c>export</c> for any failed export.</summary>
    [Parameter]
    public EventCallback<Exception> OnLoadFailed { get; set; }

    /// <summary>The words the grid shows and says to screen readers.</summary>
    [Parameter]
    public DataGridLabels Labels { get; set; } = new();

    /// <summary>Lets the user reorder rows held in <see cref="Items"/>, by dragging a row's handle or with the arrow
    /// keys on it, while the grid isn't sorted or filtered. Raised with the move; apply it to the items, as
    /// <see cref="SortableMove{TItem}.ApplyTo"/> does, and the grid shows the new order. Each row's handle is a menu
    /// with a script of its own, so give a grid of many rows a <see cref="PageSize"/>. A move from another list of the
    /// <see cref="MoveGroup"/> is raised here, on the grid it goes to; apply it to both with
    /// <see cref="SortableMove{TItem}.ApplyBetween"/>. A tree grid moves its rows with <see cref="OnTreeMove"/>
    /// instead.</summary>
    [Parameter]
    public EventCallback<SortableMove<TItem>> OnMove { get; set; }

    /// <summary>Asked while a row is dragged over a place, before a move is made, and as a row's handle menu opens,
    /// about the place each of Move up, Move down, Move to start and Move to end goes; the menu turns off a refused
    /// move without saying why. A refusal's reason shows beside the drop and is read out when a move is tried. A move
    /// from another list of the <see cref="MoveGroup"/> is checked here, on the grid it goes to, and not on the list it
    /// leaves.</summary>
    [Parameter]
    public Func<SortableMove<TItem>, Task<MoveCheck>>? CanMove { get; set; }

    /// <summary>A name shared with the <see cref="TbSortable{TItem}"/> lists and other grids that rows move between,
    /// such as an unassigned list beside an assigned grid, and with each open column of a <see cref="TbKanban{TItem}"/>
    /// and each <see cref="TbTreeView{TItem, TKey}"/> with that <c>MoveGroup</c>, which checks and raises a row moved
    /// into it as a <see cref="TreeMove{TItem}"/>. A row moves to another list of the group by a drag or from its
    /// handle's menu, which lists the others. A move is checked with <see cref="CanMove"/> and raised on
    /// <see cref="OnMove"/> of the list it goes to, not the one it leaves, with
    /// <see cref="SortableMove{TItem}.FromList"/> and <see cref="SortableMove{TItem}.ToList"/> naming the two; apply it
    /// to both with <see cref="SortableMove{TItem}.ApplyBetween"/>. The lists must have the same item type. Needs a
    /// <see cref="MoveListId"/> and an <see cref="AriaLabel"/>, which names the grid in the other lists' menus and in
    /// what is read out. Rows move to and from the grid only while they can move within it: with an
    /// <see cref="OnMove"/> and <see cref="Items"/>, unsorted, unfiltered and ungrouped. A tree grid can't join one.
    /// </summary>
    [Parameter]
    public string? MoveGroup { get; set; }

    /// <summary>Names this grid in a move's <see cref="SortableMove{TItem}.FromList"/> and
    /// <see cref="SortableMove{TItem}.ToList"/>, such as <c>"assigned"</c>. Required with a <see cref="MoveGroup"/>,
    /// and unique within it. A move within the grid names it as both ends.</summary>
    [Parameter]
    public string? MoveListId { get; set; }

    /// <summary>Lets the user move a tree grid's rows before, after or into other rows, by dragging a row's handle,
    /// with keys on it or from its menu, while the grid isn't sorted. Raised with what moved and where to, as a
    /// <see cref="TbTreeView{TItem, TKey}"/>'s <c>OnMove</c> is. The grid doesn't move the rows: apply the move to your
    /// items, and the grid builds its rows again from them once this returns. It needs a
    /// <see cref="ChildrenSelector"/>; a grid without one moves its rows with <see cref="OnMove"/>.</summary>
    [Parameter]
    public EventCallback<TreeMove<TItem>> OnTreeMove { get; set; }

    /// <summary>Asked whether a tree grid's row may move: as its handle is dragged over a place, before a move from
    /// the keys or the menu, and as a row's move menu opens. The menu turns off a move refused at every place it could
    /// go, without saying why. Refuse with <see cref="MoveCheck.Refuse"/> and a reason, which shows beside a place a
    /// drag is over and is read out when a move is tried. A row can never move into itself or a row under it,
    /// whatever this says.</summary>
    [Parameter]
    public Func<TreeMove<TItem>, Task<MoveCheck>>? CanTreeMove { get; set; }

    /// <summary>Where <see cref="OnTreeMove"/> lets rows move to, relative to the row they're dropped on: before it,
    /// after it or into it. A drag splits each row among the allowed places, as a tree view's does, a key for a place
    /// that isn't allowed does nothing, and the handle's menu leaves it out. With only Inside, though, Up and Down
    /// file the row into the nearest showing row that takes it, and Alt+Shift+Left (Alt+Shift+Right right to left), or
    /// Move out one level, files it into its parent's parent. Defaults to <see cref="TreeMovePositions.All"/>.</summary>
    [Parameter]
    public TreeMovePositions TreeMovePositions { get; set; } = TreeMovePositions.All;

    /// <summary>Where other rows may move to, relative to each item's row, for a tree grid such as one whose folders
    /// take rows into them and whose files don't:
    /// <c>entry => entry.IsFolder ? TreeMovePositions.All : TreeMovePositions.Before | TreeMovePositions.After</c>. It
    /// can only narrow <see cref="TreeMovePositions"/>, so a place must be in both. It doesn't limit where the row
    /// itself moves; <see cref="CanTreeMove"/> can refuse that. A drag, the move keys and the handle's menu all follow
    /// it. When no row takes moves before or after it, set <see cref="TreeMovePositions"/> to Inside as well, so the
    /// move keys file rows into others. It runs as each row renders, so keep it fast, and don't let it throw: an
    /// exception there takes the page down. When it reads more than the item, call <see cref="RenderRows"/> after that
    /// changes. When null, every row takes the moves in <see cref="TreeMovePositions"/>.</summary>
    [Parameter]
    public Func<TItem, TreeMovePositions>? TreeRowMovePositions { get; set; }

    /// <summary>A label the grid's use is counted under, such as <c>"jobs"</c>, so the app can see how people use it
    /// through the <c>Trailblazor</c> meter: shown when it renders, and used with the action <c>sort</c>,
    /// <c>filter</c>, <c>page</c>, <c>set_page_size</c>, <c>select</c>, <c>move</c>, <c>group</c>, <c>expand</c>,
    /// <c>collapse</c>, <c>edit</c>, <c>open_detail</c>, <c>close_detail</c>, <c>export_csv</c>,
    /// <c>export_excel</c> or <c>export_pdf</c> each time the user does one, <c>activate</c> each time
    /// <see cref="OnRowClick"/> is raised, and <c>refuse</c> each time
    /// <see cref="CanMove"/>, <see cref="CanTreeMove"/>, or the <c>CanMove</c> of another list of the
    /// <see cref="MoveGroup"/> that a row goes to refuses a row move. A <see cref="DataProvider"/> that fails
    /// to load the rows is counted in <c>trailblazor.control.failed</c> as <c>load</c>, a failed export as
    /// <c>export</c>, and, on .NET 11, an <c>AsyncValidationAttribute</c> that throws while checking an edited
    /// value as <c>validate</c>. Each call for the rows shown runs in a span from the <c>Trailblazor</c> source and is
    /// timed in <c>trailblazor.load.duration</c>. Which column, filter value, page, group, rows or value is never
    /// recorded. It names the grid, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private IBrowserService Browser { get; set; } = default!;

    [CascadingParameter]
    private TimeZoneInfo? CascadedTimeZone { get; set; }

    // The zone a column shows a DateTimeOffset in, the same as every other date the library shows.
    internal TimeZoneInfo ShownTimeZone => ShownTime.Zone(null, CascadedTimeZone, Services);

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private bool CountUnknown => _uncounted && !_reach.Ended;

    // Without a count, the pager offers the pages up to the furthest reached, and the next.
    private int PageCount => _pageSize is not { } size ? 1
        : CountUnknown ? (_reach.Reached + size - 1) / size + 1 : Math.Max(1, (_total + size - 1) / size);

    // A provider's rows aren't all loaded, so a virtualized grid's box selects them only as every matching row. A
    // virtualized tree holds every top row, so its box selects the rows it shows.
    private bool CanSelectAll => SelectsAllMatching || !(Virtualize && DataProvider is not null) || VirtualizesTree;

    private bool SelectsAllMatching => SelectionMode == SelectionMode.Multiple && DataProvider is not null && !IsTree
        && AllMatchingChanged.HasDelegate;

    // A virtualized or paged table shows only some of its rows, so it numbers them among all of them. A detail row has
    // no number of its own, and a paged tree's provider counts only its top rows, so those leave numbering to the page.
    private bool NumbersRows => Virtualize || _pageSize is not null && DetailTemplate is null && !IsTree;

    // Rows being added come before the body, so they are numbered from just under the headers.
    private int? RowIndexOf(int at) => NumbersRows ? RowsAboveBody + at + 1 : null;

    // A numbered table's aria-rowcount and aria-rowindex count its header rows too.
    private int HeaderRowCount => BandDepth + (HasFilterRow ? 2 : 1);

    // The rows being added, which a virtualized grid keeps above the rows it draws as they scroll.
    private int NewRowCount => _added.Count + (AddingInRow is null ? 0 : 1);

    // The headers come first, with the pinned top rows that stay in view with them, then a virtualized grid's rows
    // being added, then the body; the pinned bottom rows sit between the body and the totals.
    private int RowsAboveBody => HeaderRowCount + (PinnedTopItems?.Count ?? 0) + NewRowCount;

    private int RowsAboveFooter => RowsAboveBody + _total + (ShowsStatus ? 1 : 0);

    // How many rows of group headings sit above the column headers.
    private int BandDepth => _shownColumns.Count == 0 ? 0 : _shownColumns.Max(column => column.Bands.Count);

    // A row of group headings: each run of shown columns in the same group, and pinned to the same side, shares one
    // heading, and a column in no group at that level gets a blank cell of its own.
    private List<(TbColumnGroup<TItem>? Group, List<TbColumnBase<TItem>> Columns)> BandsAt(int level)
    {
        List<(TbColumnGroup<TItem>? Group, List<TbColumnBase<TItem>> Columns)> bands = [];
        foreach (var column in _shownColumns)
        {
            var group = level < column.Bands.Count ? column.Bands[level] : null;
            if (group is not null && bands is [.., var last] && last.Group == group
                && PinOf(last.Columns[^1]) == PinOf(column))
            {
                last.Columns.Add(column);
            }
            else
            {
                bands.Add((group, [column]));
            }
        }

        return bands;
    }

    // A blank cell under the first or last column of the column's innermost group carries that group's edge down,
    // so the edge runs through every row of headings below the group's own.
    private string? BandEdge(TbColumnBase<TItem> column)
    {
        if (column.Bands is not [.., var group])
        {
            return null;
        }

        var at = _shownColumns.IndexOf(column);
        bool Shares(int beside) => beside >= 0 && beside < _shownColumns.Count
            && _shownColumns[beside].Bands.Contains(group) && PinOf(_shownColumns[beside]) == PinOf(column);
        return (Shares(at - 1), Shares(at + 1)) switch
        {
            (false, false) => "start end",
            (false, true) => "start",
            (true, false) => "end",
            _ => null,
        };
    }

    // A heading pinned to the end sticks where its last column does; one pinned to the start, where its first does.
    private string? BandPinStyle(List<TbColumnBase<TItem>> columns) =>
        PinStyle(PinOf(columns[0]) == ColumnPin.End ? columns[^1] : columns[0]);

    // Editing a cell or opening a tree's rows, as much as moving between cells, makes the table an ARIA grid.
    private bool IsGrid => CellNavigation || CellSelection || IsTree || _columns.Any(CanEdit) || CanAdd;

    private bool IsTree => ChildrenSelector is not null || LoadChildren is not null;

    // A row's children: those ChildrenSelector gives, or those LoadChildren has loaded.
    private IEnumerable<TItem>? ChildrenOf(TItem item) => ChildrenSelector is { } children ? children(item)
        : _loadedChildren.TryGetValue(KeyOf(item), out var loaded) ? loaded : null;

    // Whether a row may have children LoadChildren hasn't loaded yet, so it shows its button.
    private bool MayLoadChildren(TItem item) => LoadChildren is not null && !_loadedChildren.ContainsKey(KeyOf(item))
        && (HasChildren?.Invoke(item) ?? true);

    private bool CanEdit(TbColumnBase<TItem> column) => column.Editor != ColumnEditor.None
        && (HasEditHandler || column.CanSet);

    // A failed, loading or empty grid shows one row saying so, which a numbered table counts and numbers too, so
    // the keyboard can reach it.
    private bool ShowsStatus => _failed || HasNoRows && (IsLoading || NewRowCount == 0);

    // A virtualized grid's provider loads a few rows at a time, so only its count says whether there are any, and a
    // window it found empty past the rows reached, as after a filter while scrolled down, doesn't.
    private bool HasNoRows => Virtualize && DataProvider is not null ? _total == 0 && !CountUnknown
        : _lines.Count == 0;

    // A grouped grid's lines count headings too, and a virtualized tree's count the children shown, so the rows the
    // filters leave are counted apart.
    private int RowCount => DataProvider is null || ProvidesGroups || VirtualizesTree ? _matched : _total;

    private int ColumnCount => _shownColumns.Count + LeadCount;

    // The cells a row draws, counting the spacers of a grid that draws only the columns in view.
    private int DrawnCount => _drawnColumns.Count + LeadCount;

    private bool HasTotals => _shownColumns.Any(column => column.HasTotal);

    // The delays of the tooltips on text that a column cuts off, or null when no column does.
    private TooltipSettings? CutTextTooltips => _shownColumns.Any(column => column.LinesShown is not null)
        ? Options.Tooltips : null;

    private TrailblazorOptions Options => Services.GetRequiredService<IOptions<TrailblazorOptions>>().Value;


    private Dictionary<string, object?> TotalsOf(IReadOnlyList<TItem> rows) =>
        _columns.Where(column => column.HasTotal).ToDictionary(column => column.Key, column => column.TotalOf(rows));

    private IReadOnlyList<GridAggregate> Aggregates =>
    [
        .. _columns.Where(column => column.Aggregate != ColumnAggregate.None)
            .Select(column => new GridAggregate(column.Key, column.Aggregate)),
    ];

    private string AggregatesKey => string.Join(",", Aggregates.Select(asked => $"{asked.Column}:{asked.Aggregate}"));

    // What the columns add to a provider's request, which can change without the user sorting, filtering or paging.
    private string ColumnsKey => $"{AggregatesKey}|{SearchedIn}";

    private string VirtualLoadKey => $"{string.Join(",", _sorts)}|{FiltersKey}|{AggregatesKey}";

    private string AggregateLabel(ColumnAggregate aggregate) => aggregate switch
    {
        ColumnAggregate.Sum => Text(Labels.Sum, TbStrings.DataGridSum),
        ColumnAggregate.Average => Text(Labels.Average, TbStrings.DataGridAverage),
        ColumnAggregate.Count => Text(Labels.Count, TbStrings.DataGridCount),
        ColumnAggregate.Min => Text(Labels.Min, TbStrings.DataGridMin),
        _ => Text(Labels.Max, TbStrings.DataGridMax),
    };

    // Rows move among all the items, so only rows held in memory, all shown in their own order, can be moved.
    private bool CanReorder => MovesItems && _sorts.Count == 0 && !Filtering && !AppliedGroups.Any();

    private bool MovesItems => OnMove.HasDelegate && Items is not null;

    private bool Filtering => AppliedFilters.Any() || Searched.Length > 0
        || (_query is not null && QueryMatcher(_query) is not null);

    private string Searched => _searchText.Trim();

    // A group on a column that isn't there, or can't group, is kept but doesn't group the rows.
    private IEnumerable<TbColumnBase<TItem>> AppliedGroups =>
        from key in _groups
        from column in _columns
        where column.Key == key && column.CanGroup
        select column;

    private bool HasGroupBy => (Items is not null || DataProvider is not null) && !IsTree
        && _columns.Any(column => column.CanGroup);

    // A filter on a column that isn't there, or can't filter, is kept but hides no rows.
    private IEnumerable<(GridFilter Filter, TbColumnBase<TItem> Column)> AppliedFilters =>
        from filter in _filters
        from column in _columns
        where column.Key == filter.Column && column.CanFilter
        select (filter, column);

    private ItemMover<TItem> Mover => _mover ??= new(Announcer, Localizer,
        () => Telemetry.Used(TelemetryName, "refuse"));

    private bool IsLoading => Loading || _loading;

    // No field shows that .NET 11's async annotations are checking pasted or filled cells, so the grid shows it's busy.
    private bool ShowsLoading => IsLoading || _cellsCheck.CurrentCount == 0;

    private string LoadFailedLabel => Labels.LoadFailed ?? Localizer[TbStrings.DataGridLoadFailed];

    private string EmptyLabel => Labels.Empty ?? Localizer[TbStrings.DataGridEmpty];

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (Items is not null && DataProvider is not null)
        {
            throw new InvalidOperationException(
                $"{nameof(TbDataGrid<TItem>)} takes {nameof(Items)} or a {nameof(DataProvider)}, not both.");
        }

        if (Items is not null && (AllMatching is not null || AllMatchingChanged.HasDelegate))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with {nameof(Items)} can't use " +
                $"{nameof(AllMatching)}; set {nameof(SelectAllPages)} to select every matching row into " +
                $"{nameof(SelectedItems)}.");
        }

        if (DataProvider is not null && SelectAllPages)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(DataProvider)} can't " +
                $"use {nameof(SelectAllPages)}, since its rows aren't all loaded; bind {nameof(AllMatching)}.");
        }

        if (DataProvider is not null && ExpandedGroupLevels is not null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(DataProvider)} can't " +
                $"use {nameof(ExpandedGroupLevels)}, since each group's rows load as it opens.");
        }

        if (ChildrenSelector is not null && LoadChildren is not null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} takes a {nameof(ChildrenSelector)} " +
                $"or a {nameof(LoadChildren)}, not both.");
        }

        // A tree's rows follow their parents, which groups or moved rows would break apart. A page of Items could start
        // with a row whose parent is on the page before, so only a provider's top rows split into pages.
        if (IsTree && (Groups is { Count: > 0 } || OnMove.HasDelegate))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(ChildrenSelector)} or " +
                $"{nameof(LoadChildren)} can't group its rows or move them with {nameof(OnMove)}; a tree grid with a " +
                $"{nameof(ChildrenSelector)} moves them with {nameof(OnTreeMove)}.");
        }

        // Children LoadChildren gave stay as they loaded, so a move the app makes wouldn't show.
        if (OnTreeMove.HasDelegate && ChildrenSelector is null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)}'s {nameof(OnTreeMove)} needs a " +
                $"{nameof(ChildrenSelector)}: it moves the rows the {nameof(ChildrenSelector)} gives. A grid with " +
                $"{nameof(LoadChildren)} can't move its rows, and a grid without children moves them with " +
                $"{nameof(OnMove)}.");
        }

        if (ChildrenSelector is not null && DataProvider is not null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(ChildrenSelector)} " +
                $"takes its rows from {nameof(Items)}; with a {nameof(DataProvider)}, load each row's children with " +
                $"{nameof(LoadChildren)}.");
        }

        if (IsTree && DataProvider is null && PageSize is not null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} with a {nameof(ChildrenSelector)} or " +
                $"{nameof(LoadChildren)} can't split {nameof(Items)} into pages; set {nameof(Virtualize)} to show " +
                $"many rows, or take the top rows from a {nameof(DataProvider)}.");
        }

        // Cards show every column and are far taller than a row, so drawing only what's in view would go wrong.
        if (Stacks && (Virtualize || VirtualizeColumns))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} that virtualizes its rows or columns "
                + $"can't stack its rows; leave out {nameof(Virtualize)} and {nameof(VirtualizeColumns)}, or "
                + $"{nameof(StackBelow)}.");
        }

        // Virtualize sizes every row alike and the grid numbers its rows, which a tall, unnumbered detail row breaks.
        if (Virtualize && DetailTemplate is not null)
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} that virtualizes its rows can't " +
                $"have a {nameof(DetailTemplate)}; open each row's details in a {nameof(TbDrawer)} instead, as " +
                "https://trailblazor.dev/components/data-grid#virtual-details shows.");
        }

        // Without a height the rows' box grows with them, so every row would count as in view.
        if (Virtualize && (!Scrolls || PageSize is not null))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} that virtualizes its rows needs a " +
                $"{nameof(Height)} or {nameof(Fill)}, and no {nameof(PageSize)}.");
        }

        JoinMoveGroup();
        if (!ReferenceEquals(Sorts, _sortsFromParent))
        {
            _sortsFromParent = Sorts;
            TakeSorts(Sorts ?? []);
        }

        if (!ReferenceEquals(Filters, _filtersFromParent))
        {
            _filtersFromParent = Filters;
            TakeFilters(Filters ?? []);
        }

        if (SearchText != _searchFromParent)
        {
            _searchFromParent = SearchText;
            _searchText = SearchText ?? "";
        }

        if (!ReferenceEquals(Query, _queryFromParent))
        {
            _queryFromParent = Query;
            _query = Query;
        }

        if (ExpandedGroupLevels != _groupLevelsFromParent)
        {
            _groupLevelsFromParent = ExpandedGroupLevels;
            StartGroups();
        }

        if (!ReferenceEquals(Groups, _groupsFromParent))
        {
            _groupsFromParent = Groups;
            TakeGroups(Groups ?? []);
        }

        if (Page != _pageFromParent)
        {
            _pageFromParent = Page;
            TakePage(Math.Max(1, Page));
        }

        if (PageSize != _pageSizeFromParent)
        {
            _pageSizeFromParent = PageSize;
            _pageSize = PageSize is > 0 ? PageSize : null;
        }

        if (!ReferenceEquals(State, _stateFromParent))
        {
            _stateFromParent = State;
            if (State is { } state)
            {
                TakeState(state);
            }
        }

        // Rows draw again for a new collection, whose items may have changed in place, or when the selection mode,
        // cell navigation, cell selection, part classes or the tree move positions change a row's markup, or
        // RowsVersion changes. Each row compares its own class and label, which may read from outside the item.
        WarnIfChangedInPlace();
        object rowOptions = (Items, SelectionMode, CellNavigation, CellSelection, Classes, GroupTemplate is null,
            TreeMovePositions, TreeRowMovePositions?.Method, RowsVersion);
        if (!rowOptions.Equals(_rowOptions))
        {
            _rowOptions = rowOptions;
            _rowVersion++;
        }

        await TakeSelectionFromParentAsync();
        TakeExpandedFromParent();
        var toLoad = TakeOpenParentsFromParent(out var reopened);
        await ShowAsync(force: false);
        if (reopened && IsTree && DataProvider is not null)
        {
            ShowProviderTree();
        }

        await Task.WhenAll(toLoad.Select(LoadChildrenOfAsync));
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        _columnsChanged = false;
        TaskCompletionSource[] drawn = [.. _drawing];
        _drawing.Clear();
        foreach (var rendered in drawn)
        {
            rendered.TrySetResult();
        }

        Telemetry.Rendered(TelemetryName);
        var pageMoved = _pageAsked is { } asked && asked != _page;
        _pageAsked = null;
        try
        {
            await FocusFilterMenusAsync();
            if (firstRender && RendererInfo.IsInteractive)
            {
                try
                {
                    await AttachAsync();
                }
                finally
                {
                    _attached.TrySetResult();
                }
            }

            if (_moveEvents is null && HandlesMoves && RendererInfo.IsInteractive)
            {
                await AttachReorderAsync();
            }

            if (_scrollAfterRender is { } scroll)
            {
                _scrollAfterRender = null;
                try
                {
                    if (_rows.Any(shown => Equals(KeyOf(shown), scroll.Key))
                        && _rowRefs.TryGetValue(scroll.Key, out var row))
                    {
                        await Browser.ScrollIntoViewAsync(row);
                    }
                }
                finally
                {
                    scroll.Done.TrySetResult();
                }
            }

            // The headers trade places as a column moves, so its menu button takes focus back in its new place.
            if (_focusColumnMenu is { } moved && _handle is not null)
            {
                _focusColumnMenu = null;
                await _handle.InvokeVoidAsync("focusColumnMenu", moved);
            }

            // A column hidden from its own menu takes that menu's button with it.
            if (_focusColumnChooser && _handle is not null)
            {
                _focusColumnChooser = false;
                await _handle.InvokeVoidAsync("focusColumnChooser");
            }

            // A column shown without a width is measured, so the user's widths hold fixed again.
            if (_measureColumn is { } shown && _handle is not null)
            {
                _measureColumn = null;
                _measuring = true;
                // A column outside the drawn window reports no width, so the next width reported is the user's.
                if (!await _handle.InvokeAsync<bool>("resizeColumn", shown, 0))
                {
                    _measuring = false;
                }
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the grid went with it.
        }

        if (pageMoved)
        {
            await PageChanged.InvokeAsync(_page);
            await StateChangedAsync();
        }

        if (_showForColumns)
        {
            _showForColumns = false;
            await ShowAsync(force: false);
            // With still no columns, ShowAsync waits again for the app's next render; otherwise the loaded rows need
            // drawing.
            if (!_showForColumns)
            {
                StateHasChanged();
            }
        }
        // Ask the provider again when a column with an Aggregate, or one a search looks in, joins or leaves after the
        // first load.
        else if (DataProvider is not null && _columnsAsked is not null && ColumnsKey != _columnsAsked)
        {
            await ShowAsync(force: false);
            StateHasChanged();
        }
    }

    /// <summary>Loads the rows again from the <see cref="DataProvider"/>, or sorts and pages <see cref="Items"/> again
    /// after they changed in place.</summary>
    public Task RefreshAsync() => RefreshAsync(_page);

    /// <summary>Loads the rows again as <see cref="RefreshAsync()"/> does, but on the given page, counted from 1,
    /// and in one request, such as page 1 after a filter outside the grid changes. A page past the last shows the last
    /// page; a <see cref="DataProvider"/> learns the new count only from the load, so it then takes a second request.
    /// Raises <see cref="PageChanged"/> when the page moves.</summary>
    public async Task RefreshAsync(int page)
    {
        var before = _page;
        TakePage(_pageSize is null ? 1 : Math.Max(1, page));
        _deleteRefused = null;
        (_itemsSeen, _itemsCountSeen) = (Items, ItemsCount);
        _rowVersion++;
        _countedFor = null;
        // The load starts first, so the parent rendering the new page doesn't ask for it again. In memory the rows are
        // counted as they're arranged, and ShowAsync raises PageChanged itself once the page is settled.
        var asked = _page;
        var show = ShowAsync(force: true, pageBefore: before);
        // A provider that answers at once may already have moved past a page beyond the last, and said so.
        if (DataProvider is not null && asked != before && _page == asked)
        {
            await PageChanged.InvokeAsync(_page);
            await StateChangedAsync();
        }

        await show;
        StateHasChanged();
    }

    /// <summary>Draws every row again. A row draws again by itself only when its item, its selection, its
    /// <see cref="RowClass"/>, its <see cref="RowLabel"/>, whether it can be selected, edited or deleted, or the columns
    /// change, so call this when a
    /// <see cref="TbColumnBase{TItem}.CellTemplate"/> shows something else that changed, such as which row is being
    /// edited. A <see cref="RowsVersion"/> does the same whenever its value changes.</summary>
    public void RenderRows()
    {
        _rowVersion++;
        StateHasChanged();
    }

    /// <summary>Shows a new item in place of the loaded one with the same <see cref="KeySelector"/> key, without
    /// loading the rows again, such as after a dialog changes one row of a <see cref="DataProvider"/>. Returns false when no
    /// loaded row has the key, as when the user has gone to another page. The row keeps its selection, its open details
    /// and any change not yet saved. It also keeps its place, even when its new values would sort it elsewhere or filter
    /// it out, and totals and counts stay as they were, until the rows next load. A child row from
    /// <see cref="LoadChildren"/> is the exception: it sorts among its siblings again at once and, in a grid with
    /// <see cref="Items"/>, the filters, totals and counts are worked out again too. For a row in <see cref="Items"/>,
    /// replace it there. After changing the same item in place, call <see cref="RenderRows"/> instead.</summary>
    /// <exception cref="InvalidOperationException">The grid has no <see cref="KeySelector"/>, or the row comes from
    /// <see cref="Items"/>.</exception>
    public bool ReplaceItem(TItem item)
    {
        if (KeySelector is null)
        {
            throw new InvalidOperationException($"{nameof(ReplaceItem)} finds the row by its key, so give the " +
                $"{nameof(TbDataGrid<TItem>)} a {nameof(KeySelector)}, such as item => item.Id.");
        }

        var key = KeyOf(item);
        if (!ReplaceLoaded(key, item))
        {
            // With LoadChildren, a key that isn't in Items may be that of a child that isn't loaded.
            if (Items is not null && (LoadChildren is null || _treeItems.ContainsKey(key)))
            {
                throw new InvalidOperationException($"{nameof(ReplaceItem)} replaces rows the grid loaded, and this " +
                    $"grid's are in {nameof(Items)}; replace the item there, and set a new collection or call " +
                    $"{nameof(RefreshAsync)}.");
            }

            return false;
        }

        // A closed group's or parent's rows aren't shown, but can be selected or changed.
        TakeReloadedItems([item]);
        if (_edit is { } edit && Equals(edit.Key, key))
        {
            edit.Item = item;
            RestartUntouchedCells(edit);
        }

        StateHasChanged();
        return true;
    }

    // The loaded rows are in the lines shown or, in a grouped grid or a tree, in the lists those lines come from, which
    // hold the rows of closed groups and parents too.
    private bool ReplaceLoaded(object key, TItem item)
    {
        if (!IsTree && !ProvidesGroups)
        {
            // The headings of groups the user just cleared stay until the rows load without them.
            var line = DataProvider is null ? -1 : _lines.FindIndex(line => line.IsRow && Equals(KeyOf(line.Item), key));
            if (line < 0)
            {
                return false;
            }

            // Virtualize draws from this same list, so the line changes in place.
            _lines[line] = _lines[line] with { Item = item };
            ShowLines(_lines);
            return true;
        }

        foreach (var rows in (IEnumerable<List<TItem>>)
            [_providerRows, .. _loadedChildren.Values, .. _groupContents.Values.Select(contents => contents.Rows)])
        {
            if (rows.FindIndex(row => Equals(KeyOf(row), key)) is var at and >= 0)
            {
                rows[at] = item;
                if (IsTree)
                {
                    ArrangeTree();
                }
                else
                {
                    ShowProviderGroups();
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>Goes to the page that holds this item's row, found by its <see cref="KeySelector"/> key, and scrolls
    /// the row into view. With a <see cref="DataProvider"/>, only a row on the current page can be found or, when
    /// <see cref="Virtualize"/> is set, only a loaded row. With <see cref="LoadChildren"/>, only a row whose parents
    /// have loaded can be found. Called before a virtualized grid's script has attached, which the grid marks with
    /// <c>data-ready</c>, it waits for the script and then scrolls.</summary>
    public async Task ScrollToAsync(TItem item)
    {
        var key = KeyOf(item);
        var opened = IsTree ? await OpenParentsOfAsync(item) : Items is not null && OpenGroupsOf(item);
        if (Virtualize)
        {
            // Virtualize draws the opened groups' lines only once the grid renders, so the scroll waits for it.
            if (opened)
            {
                await NextRenderAsync();
            }

            if (RendererInfo.IsInteractive)
            {
                await _attached.Task;
            }

            var at = DrawsHeldLines ? PlaceOf(_lines, key)
                : _rows.FindIndex(row => Equals(KeyOf(row), key)) is var loaded and >= 0 ? _rowsStart + loaded : -1;
            if (_handle is not null && at >= 0)
            {
                await _handle.InvokeVoidAsync("scrollToRow", IdOf(item), at);
            }

            return;
        }

        if (_pageSize is { } size && Items is not null && PlaceOf(Lines(Arranged().ToList()), key) is var index
            and >= 0)
        {
            await GoToPageAsync(index / size + 1);
        }

        _scrollAfterRender?.Done.TrySetResult();
        var done = new TaskCompletionSource();
        _scrollAfterRender = (key, done);
        StateHasChanged();
        await done.Task;
    }

    // Rows added to a batch grid show at the top, the newest first, each keyed by its own key, then the new row a row
    // edit opens.
    private void NewRows(RenderTreeBuilder builder)
    {
        var at = -NewRowCount;
        foreach (var (key, item) in _added.Reverse())
        {
            builder.OpenComponent<GridRow<TItem>>(0);
            builder.SetKey(key);
            builder.AddComponentParameter(1, nameof(GridRow<TItem>.Item), item);
            builder.AddComponentParameter(2, nameof(GridRow<TItem>.Version), _rowVersion);
            builder.AddComponentParameter(3, nameof(GridRow<TItem>.Editing),
                _edit is { } edit && Equals(edit.Key, key) ? (edit, _editVersion) : null);
            var attributes = RowAttributes?.Invoke(item);
            builder.AddComponentParameter(4, nameof(GridRow<TItem>.ChildContent),
                Row(item, key, false, at++, null, AddedLabelOf(key), false, null, attributes));
            builder.AddComponentParameter(5, nameof(GridRow<TItem>.Attributes), attributes);
            builder.CloseComponent();
        }

        if (AddingInRow is { } adding)
        {
            builder.AddContent(6, Row(adding.Item, NewRowKey, false, at, null, Text(Labels.NewRow,
                TbStrings.DataGridNewRow), false, null, null));
        }
    }

    // An added row is named by the first text typed into it, so several can be told apart, or else as a new row.
    private string AddedLabelOf(object key) => _shownColumns
        .Select(column => ChangeOf(key, column) is { } change ? column.TextOf(change.Value) : null)
        .FirstOrDefault(text => !string.IsNullOrEmpty(text)) ?? Text(Labels.NewRow, TbStrings.DataGridNewRow);

    // Each row is a component of its own, so one row can draw again without the rest; it's added here because markup
    // can't name an internal component.
    private void Rows(RenderTreeBuilder builder)
    {
        foreach (var line in _lines)
        {
            AddLine(builder, line);
        }
    }

    // A virtualized grid numbers its lines after the rows being added, so they draw again as those come and go.
    private (int, int) LinesVersion => (_rowVersion, Virtualize ? NewRowCount : 0);

    // Virtualize draws each line it shows in one region, so the lines keep their keys among themselves.
    private RenderFragment<GridLine> LineContent => line => builder => AddLine(builder, line);

    private void AddLine(RenderTreeBuilder builder, GridLine line)
    {
        if (line.Group is { } group)
        {
            AddGroupRow(builder, group, line.Index);
        }
        else if (line.Totals is { } totals)
        {
            builder.OpenComponent<GridRow<GroupTotalsLine>>(0);
            builder.SetKey((totals.Group.Key, "totals"));
            builder.AddComponentParameter(1, nameof(GridRow<GroupTotalsLine>.Item), totals);
            builder.AddComponentParameter(2, nameof(GridRow<GroupTotalsLine>.Version), LinesVersion);
            builder.AddComponentParameter(3, nameof(GridRow<GroupTotalsLine>.ChildContent),
                GroupTotalsRow(totals, line.Index));
            builder.CloseComponent();
        }
        else
        {
            AddRow(builder, line.Item, line.Index, line.Tree);
        }
    }

    // A heading keeps its key as it opens and closes, so focus stays on its button.
    private void AddGroupRow(RenderTreeBuilder builder, GroupHeading group, int at)
    {
        builder.OpenComponent<GridRow<GroupHeading>>(0);
        builder.SetKey(group.Key);
        builder.AddComponentParameter(1, nameof(GridRow<GroupHeading>.Item), group);
        builder.AddComponentParameter(2, nameof(GridRow<GroupHeading>.Version), LinesVersion);
        builder.AddComponentParameter(3, nameof(GridRow<GroupHeading>.ChildContent), GroupRow(group, at));
        builder.CloseComponent();
    }

    private void AddRow(RenderTreeBuilder builder, TItem item, int at, TreePlace? tree = null)
    {
        var key = KeyOf(item);
        var selected = IsSelected(item);
        var rowClass = RowClass?.Invoke(item);
        var attributes = RowAttributes?.Invoke(item);
        var label = RowLabel?.Invoke(item);
        builder.OpenComponent<GridRow<TItem>>(0);
        builder.SetKey(key);
        builder.AddComponentParameter(1, nameof(GridRow<TItem>.Item), item);
        builder.AddComponentParameter(2, nameof(GridRow<TItem>.Selected), selected);
        builder.AddComponentParameter(3, nameof(GridRow<TItem>.Class), rowClass);
        builder.AddComponentParameter(4, nameof(GridRow<TItem>.Label), label);
        // A numbered row draws again when its place changes, as when a provider sorts the page it shows.
        builder.AddComponentParameter(5, nameof(GridRow<TItem>.Version),
            (LinesVersion, RowVersion?.Invoke(item), RowIndexOf(at), _spanShapes.GetValueOrDefault(key),
                (CanSelect(item), CanEditRow(item), CanDeleteRow(item))));
        builder.AddComponentParameter(6, nameof(GridRow<TItem>.Editing),
            _edit is { } edit && Equals(edit.Key, key) ? (edit, _editVersion) : null);
        var expanded = HasDetails && IsExpanded(item);
        builder.AddComponentParameter(7, nameof(GridRow<TItem>.Expanded), expanded);
        builder.AddComponentParameter(8, nameof(GridRow<TItem>.Tree), tree);
        builder.AddComponentParameter(9, nameof(GridRow<TItem>.ChildContent),
            Row(item, key, selected, at, rowClass, label, expanded, tree, attributes));
        builder.AddComponentParameter(10, nameof(GridRow<TItem>.Attributes), attributes);
        builder.CloseComponent();
        if (expanded)
        {
            AddDetailRow(builder, item, key);
        }
    }

    // Drawn with the grid rather than with its row, so details that show the page's own state stay up to date, and
    // keyed beside the row, so they move with it when the rows reorder rather than being drawn anew.
    private void AddDetailRow(RenderTreeBuilder builder, TItem item, object key)
    {
        builder.OpenElement(9, "tr");
        builder.SetKey((key, "detail"));
        builder.AddAttribute(10, "id", DetailId(key));
        builder.AddAttribute(11, "data-part", "detail");
        builder.AddAttribute(12, "class", "tb-data-grid__detail");
        builder.OpenElement(13, "td");
        builder.AddAttribute(14, "colspan", DrawnCount);
        builder.AddAttribute(15, "data-part", "detail-cell");
        builder.AddAttribute(16, "class", "tb-data-grid__detail-cell");
        builder.AddContent(17, DetailTemplate!(item));
        builder.CloseElement();
        builder.CloseElement();
    }

    // Virtualize draws the lines the grid holds: Items, a provider's groups or a provider's tree. Otherwise it asks the
    // provider for the rows it draws.
    private bool DrawsHeldLines => DataProvider is null || VirtualizesGroups || VirtualizesTree;

    private ItemsProviderDelegate<GridLine>? VirtualRowsProvider => DrawsHeldLines ? null : LoadVirtualRowsAsync;

    // A guess at a row's height, matching the stylesheet's comfortable density; Virtualize corrects it once it scrolls.
    private float RowSize => Size switch
    {
        Size.Small => 32,
        Size.Large => 52,
        _ => 44,
    };

    // A virtualized grid's provider loads the rows Virtualize asks for, sorted and filtered as the grid is.
    private async ValueTask<ItemsProviderResult<GridLine>> LoadVirtualRowsAsync(ItemsProviderRequest request)
    {
        TypeFilters();
        var asked = new GridRequest(request.StartIndex, request.Count, [.. _sorts])
        {
            Filters = [.. _filters],
            Search = SearchOrNull,
            SearchColumns = SearchedKeys,
            Query = _query,
            Aggregates = Aggregates,
        };
        _columnsAsked = ColumnsKey;
        _loaded = VirtualLoadKey;
        _loading = true;
        _failed = false;
        GridResult<TItem> result;
        List<TItem> rows;
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            result = await DataProvider!(asked, request.CancellationToken);
            rows = [.. result.Items];
        }
        // Virtualize drops a load it has moved past and expects that load to throw OperationCanceledException.
        catch (Exception) when (request.CancellationToken.IsCancellationRequested)
        {
            call?.Finish("canceled");
            throw new OperationCanceledException(request.CancellationToken);
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            _loading = false;
            _total = 0;
            await ShowLoadFailedAsync(exception);
            StateHasChanged();
            return new([], 0);
        }

        // A load the provider finished after Virtualize moved past it mustn't replace the rows of a newer one.
        if (request.CancellationToken.IsCancellationRequested)
        {
            call?.Finish("canceled", rows.Count);
            throw new OperationCanceledException(request.CancellationToken);
        }

        _loading = false;
        try
        {
            ShowLines([.. rows.Select((row, index) => new GridLine(row, request.StartIndex + index))]);
        }
        catch (RepeatedKeyException clash)
        {
            call?.Finish("failed", failure: clash);
            _total = 0;
            await ShowLoadFailedAsync(clash);
            StateHasChanged();
            return new([], 0);
        }

        call?.Finish("succeeded", rows.Count);
        _totals = new(result.Totals);
        _rowsStart = request.StartIndex;
        if (result.TotalCount is { } total)
        {
            _total = total;
            _uncounted = false;
        }
        else
        {
            TakeUncounted(request.StartIndex, rows.Count, result.HasMore);
        }

        if (_total == 0 && !CountUnknown)
        {
            Announcer.Polite(EmptyLabel);
        }

        StateHasChanged();
        // Virtualize sizes its scroll by the count, so while more rows follow, the count runs a page past those loaded.
        return new(_lines, CountUnknown ? _reach.VirtualizeCount(request.Count) : _total);
    }

    // A render already under way when a wait starts can finish without the change, so a wait counts only a render
    // that starts after it.
    private void TakeRenderWait()
    {
        if (_nextRender is { } waiting)
        {
            _nextRender = null;
            _drawing.Add(waiting);
        }
    }

    // The render is captured before it is asked for, since it can finish while StateHasChanged runs.
    private Task NextRenderAsync()
    {
        var rendered = _nextRender ??= new();
        StateHasChanged();
        return rendered.Task;
    }

    // Razor wraps a null handler in a callback that has nothing to run but still draws the browser's events to the
    // server, so a null handler maps to the default callback, which renders none.
    private EventCallback<TArgs> Handler<TArgs>(Func<TArgs, Task>? handler) =>
        handler is null ? default : EventCallback.Factory.Create(this, handler);

    private EventCallback<TArgs> Handler<TArgs>(Func<Task>? handler) =>
        handler is null ? default : EventCallback.Factory.Create<TArgs>(this, handler);

    // Runs a change the user made and counts it once it has finished, the app's callbacks included.
    private async Task AnsweredAsync(Func<Task> change)
    {
        try
        {
            await change();
        }
        finally
        {
            _answered++;
            StateHasChanged();
        }
    }

    private static decimal? NumberOf(object? value) => NumberTypes.TryToDecimal(value, out var number) ? number : null;

    // A line the grid draws: an item's row, a group's heading or a group's totals, with its place among all the lines,
    // and a tree row's place in the tree.
    private readonly record struct GridLine(TItem Item, int Index, GroupHeading? Group = null,
        GroupTotalsLine? Totals = null, TreePlace? Tree = null)
    {
        public bool IsRow => Group is null && Totals is null;
    }

    private sealed record GroupTotalsLine(GroupHeading Group, IReadOnlyDictionary<string, object?> Values);

    private sealed record GroupHeading(GroupKey Key, int Level, string Column, string? Value, int Count, bool Open,
        bool Loading = false, IReadOnlyDictionary<string, object?>? Totals = null, object? Shared = null);

    // A group's column and value within its outer group. As its own type, it also keys the heading apart from every
    // row.
    private sealed record GroupKey(GroupKey? Outer, string Column, object? Value);

    // What the first render guesses, since only data-grid.js can measure whether the box overflows.
    private bool ScrollIsTabStop => Scrolls && !IsGrid;

    private bool Scrolls => Height is not null || Fill;

    private bool _sortKeyHasShift;

    // Columns and groups, each added to the group it's written in, or to the grid, in the order they're written.
    internal void AddMember(object member, TbColumnGroup<TItem>? group)
    {
        (group?.Members ?? _members).Add(member);
        TakeColumnsInOrder();
        StateHasChanged();
    }

    private void TakeColumnsInOrder()
    {
        _columns.Clear();
        _columns.AddRange(ColumnsOf(_members));
    }

    private static IEnumerable<TbColumnBase<TItem>> ColumnsOf(List<object> members) => members.SelectMany(member =>
        member is TbColumnGroup<TItem> group ? ColumnsOf(group.Members) : [(TbColumnBase<TItem>)member]);

    // Pinned columns show at their side, those pinned at the start first and those pinned at the end last.
    // Within its side, a column named in the saved order takes its place there, ahead of any it doesn't name.
    // A saved state that hides every column shows them all, so the grid is never empty.
    private void ArrangeColumns()
    {
        _arrangedColumns = [.. _columns.OrderBy(column => PinOf(column) switch
        {
            ColumnPin.Start => 0,
            ColumnPin.End => 2,
            _ => 1,
        }).ThenBy(column => _order.IndexOf(column.Key) is >= 0 and var at ? at : int.MaxValue)];
        var shown = _arrangedColumns.Where(column => !(HideableColumns && column.Hideable
            && _hidden.Contains(column.Key))).ToList();
        _shownColumns = shown.Count > 0 ? shown : _arrangedColumns;
    }

    // The selection and order columns lead each row, so they stay with the columns pinned at the start.
    private bool PinsLead => _shownColumns is [var first, ..] && PinOf(first) == ColumnPin.Start;

    private int LeadCount => (HasMoveColumn ? 1 : 0) + (HasDetails ? 1 : 0) + (CanDelete ? 1 : 0)
        + (SelectionMode == SelectionMode.None ? 0 : 1);

    private bool HasDetails => DetailTemplate is not null;

    // A row leads with its move handle, then its details button, its Delete button and its selection box.
    private int DetailSlot => HasMoveColumn ? 1 : 0;

    private int DeleteSlot => DetailSlot + (HasDetails ? 1 : 0);

    private string? LeadPin => PinsLead ? "start" : null;

    private string? LeadStyle(int slot) => PinsLead ? StartPinStyle(slot) : null;

    private string? PinSide(TbColumnBase<TItem> column) =>
        PinOf(column) == ColumnPin.None ? null : PinOf(column).ToString().ToLowerInvariant();

    // A pinned cell sticks just after the cells pinned before it on its side; the grid's script measures their widths
    // into variables numbered from that side.
    private string? PinStyle(TbColumnBase<TItem> column)
    {
        var at = _shownColumns.IndexOf(column);
        return PinOf(column) switch
        {
            ColumnPin.Start => StartPinStyle(LeadCount + at),
            ColumnPin.End => $"inset-inline-end: var(--_tb-data-grid-pin-end-{_shownColumns.Count - 1 - at}, 0px)",
            _ => null,
        };
    }

    private string? HeaderStyle(TbColumnBase<TItem> column) =>
        Styles.Join(WidthOf(column) is { } width ? $"width: {width}" : null,
            MinWidthOf(column) is { } least ? $"min-inline-size: {least}" : null, PinStyle(column));

    // Text wraps, so a column of text keeps room for a few words unless it has a Width, and a narrow grid scrolls
    // sideways first. Columns drawn only while in view keep the pixel widths the grid works their places out from.
    private string? MinWidthOf(TbColumnBase<TItem> column) =>
        CanResize(column) ? column.MinWidth ?? EditorWidth(column) ?? "8rem"
        : VirtualizeColumns ? null
        : column.MinWidth ?? (column.HoldsText && column.Width is null ? "8rem" : EditorWidth(column));

    // A date or time editor in a cell can't widen its column as it opens, so a column with no Width keeps room for the
    // editor's longest text and its button. The rem part covers the cell's and the box's padding and the button.
    // Columns drawn only while in view keep the pixel widths the grid works their places out from.
    private string? EditorWidth(TbColumnBase<TItem> column)
    {
        if (column.Width is not null || VirtualizeColumns || EditMode == GridEditMode.Form || !CanEdit(column))
        {
            return null;
        }

        var culture = CalendarDates.Gregorian(CultureInfo.CurrentCulture);
        var date = column.Format is { Length: > 1 } format ? format : culture.DateTimeFormat.ShortDatePattern;
        return column.Editor switch
        {
            ColumnEditor.Date => Room(CalendarDates.LongestDate(date, culture), 6),
            ColumnEditor.Time => Room(CalendarDates.LongestTime("t", CultureInfo.CurrentCulture), 6),
            ColumnEditor.DateAndTime or ColumnEditor.DateAndTimeWithOffset =>
                Room(CalendarDates.LongestDate(culture.DateTimeFormat.ShortDatePattern, culture)
                    + CalendarDates.LongestTime("t", culture) + 2, 9),
            _ => null,
        };

        static string Room(int chars, int rem) => $"calc({chars}ch + {rem}rem)";
    }

    private string? WidthOf(TbColumnBase<TItem> column) => VirtualizeColumns
        ? $"{PixelsOf(column).ToString(CultureInfo.InvariantCulture)}px"
        : _widths.TryGetValue(column.Key, out var width) ? $"{width.ToString(CultureInfo.InvariantCulture)}px" : column.Width;

    private bool CanResize(TbColumnBase<TItem> column) => ResizableColumns && column.Resizable;

    private string? KeptWidth(TbColumnBase<TItem> column) =>
        _widths.TryGetValue(column.Key, out var width) ? width.ToString(CultureInfo.InvariantCulture) : null;

    // How far a column menu's Make wider and Make narrower move the column's edge, in pixels.
    private const double WidthStep = 32;

    // How far Left and Right move the edge of a column resized with the keys, and Shift with them, in pixels.
    private const double KeyStep = 16;
    private const double LargeKeyStep = 64;

    // A resize with the keys under way: its column, the widths Escape goes back to and the column's narrowest width.
    private sealed record KeyResize(string Column, Dictionary<string, double> Before, double Least);

    // Widths the user set hold; the browser's own layout would squeeze them when the rows are wider than the grid. A
    // fixed layout gives a column without a width nothing, so until every column has one, the widths only guide the
    // browser's layout.
    private bool HasFixedWidths => ResizableColumns && _shownColumns.Count > 0
        && _shownColumns.All(column => _widths.ContainsKey(column.Key));

    // A width the user set counts once the app's StateChanged has run; one the grid measured for itself doesn't.
    private Task OnColumnWidthsAsync(ColumnWidthsEventArgs e)
    {
        if (_measuring)
        {
            _measuring = false;
            return TakeWidthsAsync(e);
        }

        Telemetry.Used(TelemetryName, "resize", _resizedBy ?? "pointer");
        _resizedBy = null;
        return AnsweredAsync(() => TakeWidthsAsync(e));
    }

    private async Task TakeWidthsAsync(ColumnWidthsEventArgs e)
    {
        _widths = WithReported(e.Widths);
        await StateChangedAsync();
    }

    // The script measures only the columns it draws, so a column it doesn't report, hidden or out of view, keeps the
    // width it had.
    private Dictionary<string, double> WithReported(Dictionary<string, double> reported)
    {
        var widths = _widths.Where(width => !reported.ContainsKey(width.Key)
                && _arrangedColumns.Any(column => column.Key == width.Key))
            .ToDictionary(width => width.Key, width => width.Value);
        foreach (var width in reported.Where(width => _columns.Any(column => column.Key == width.Key)))
        {
            widths[width.Key] = Math.Round(width.Value);
        }

        return widths;
    }

    private async Task StartKeyResizeAsync(TbColumnBase<TItem> column)
    {
        if (_handle is not null)
        {
            await _handle.InvokeVoidAsync("startKeyResize", column.Key);
        }
    }

    // Starting fixes every column at its width, as a drag does, and only a kept width reaches the app.
    private Task OnColumnKeyResizeAsync(ColumnKeyResizeEventArgs e)
    {
        if (_columns.FirstOrDefault(column => column.Key == e.Column) is not { } column || !CanResize(column))
        {
            return Task.CompletedTask;
        }

        if (e.Action == "start")
        {
            _keyResize = new(column.Key, _widths, Math.Ceiling(e.MinWidth));
            _widths = WithReported(e.Widths);
            Announcer.Polite(Format(Labels.Resizing, TbStrings.DataGridResizing, column.Heading, WidthIn(column)));
            return Task.CompletedTask;
        }

        if (_keyResize is not { } resize || resize.Column != column.Key)
        {
            return Task.CompletedTask;
        }

        switch (e.Action)
        {
            case "left" or "right":
                // The key toward the column's moving edge widens it: Right, or Left when the grid reads right to left.
                var wider = e.Action == "right" != e.RightToLeft;
                var step = (e.ShiftKey ? LargeKeyStep : KeyStep) * (wider ? 1 : -1);
                _widths[column.Key] = Math.Max(resize.Least, WidthIn(column) + step);
                Announcer.Polite(Format(Labels.ResizeWidth, TbStrings.DataGridResizeWidth, WidthIn(column)));
                return Task.CompletedTask;
            case "keep":
                _keyResize = null;
                Announcer.Polite(Format(Labels.ResizeKept, TbStrings.DataGridResizeKept, column.Heading,
                    WidthIn(column)));
                Telemetry.Used(TelemetryName, "resize", "keyboard");
                return AnsweredAsync(StateChangedAsync);
            case "cancel":
                _keyResize = null;
                _widths = resize.Before;
                Announcer.Polite(Text(Labels.ResizeCanceled, TbStrings.DataGridResizeCanceled));
                return Task.CompletedTask;
            default:
                return Task.CompletedTask;
        }
    }

    private double WidthIn(TbColumnBase<TItem> column) => _widths.GetValueOrDefault(column.Key);

    private async Task StepWidthAsync(MouseEventArgs args, TbColumnBase<TItem> column, double delta)
    {
        if (_handle is not null)
        {
            _resizedBy = ControlTelemetry.InputOf(args);
            await _handle.InvokeVoidAsync("resizeColumn", column.Key, delta);
        }
    }

    private async Task FitWidthAsync(MouseEventArgs args, TbColumnBase<TItem> column)
    {
        if (_handle is not null)
        {
            _resizedBy = ControlTelemetry.InputOf(args);
            await _handle.InvokeVoidAsync("fitColumn", column.Key);
            Announcer.Polite(Format(Labels.FittedToContent, TbStrings.DataGridFittedToContent, column.Heading));
        }
    }

    // A menu with nothing to do would be an empty tab stop, as for a column that can't be resized and is alone on its
    // pinned side.
    private bool HasColumnMenu(TbColumnBase<TItem> column) => CanResize(column) || CanHide(column) || PinnableColumns
        || ReorderableColumns && (NeighborOf(column, -1) ?? NeighborOf(column, 1)) is not null;

    // The last column shown stays, so the grid is never empty.
    private bool CanHide(TbColumnBase<TItem> column) =>
        HideableColumns && column.Hideable && _shownColumns.Contains(column) && _shownColumns.Count > 1;

    private bool CanShowOrHide(TbColumnBase<TItem> column) => !_shownColumns.Contains(column) || CanHide(column);

    private async Task SetColumnShownAsync(TbColumnBase<TItem> column, bool shown, string? input)
    {
        Telemetry.Used(TelemetryName, shown ? "show" : "hide", input);
        // A saved state that hid every column shows them all, so drop any hidden key whose column is now in view.
        _hidden = [.. _hidden.Where(key => key != column.Key && !_shownColumns.Any(other => other.Key == key))];
        if (!shown)
        {
            _hidden.Add(column.Key);
        }
        else if (ResizableColumns && _widths.Count > 0 && !_widths.ContainsKey(column.Key))
        {
            _measureColumn = column.Key;
        }

        // Rows draw again only when told, and both their cells and what a search finds follow the shown columns.
        _rowVersion++;
        ArrangeColumns();
        var rows = RowCount;
        var show = ShowAsync(force: false);
        await StateChangedAsync();
        await show;
        if (RowCount != rows)
        {
            AnnounceRowsShown();
        }
    }

    private async Task HideFromMenuAsync(TbColumnBase<TItem> column, MouseEventArgs args)
    {
        _focusColumnChooser = true;
        Announcer.Polite(Format(Labels.ColumnHidden, TbStrings.DataGridColumnHidden, column.Heading));
        await SetColumnShownAsync(column, false, ControlTelemetry.InputOf(args));
    }

    // The neighbor a column trades places with, among the columns pinned to its side.
    private TbColumnBase<TItem>? NeighborOf(TbColumnBase<TItem> column, int by)
    {
        var side = _shownColumns.Where(other => PinOf(other) == PinOf(column)).ToList();
        var at = side.IndexOf(column) + by;
        return at >= 0 && at < side.Count ? side[at] : null;
    }

    private async Task OnColumnOrderAsync(ColumnOrderEventArgs e, string? input)
    {
        Telemetry.Used(TelemetryName, "reorder", input);
        // The script reports only the columns it draws, so a column it doesn't report, hidden or out of view, keeps its
        // place, and the reported ones take the places they held, in their new order.
        var moved = e.Order.Where(key => _arrangedColumns.Any(column => column.Key == key)).Distinct().ToList();
        var next = new Queue<string>(moved);
        _order = [.. _arrangedColumns.Select(column => moved.Contains(column.Key) ? next.Dequeue() : column.Key)];

        // Rows draw again only when told, and their cells follow the columns' order.
        _rowVersion++;
        await StateChangedAsync();
    }

    private async Task MoveColumnAsync(TbColumnBase<TItem> column, int by, MouseEventArgs args)
    {
        if (NeighborOf(column, by) is not { } neighbor)
        {
            return;
        }

        var keys = _shownColumns.Select(other => other.Key).ToList();
        var (from, to) = (keys.IndexOf(column.Key), keys.IndexOf(neighbor.Key));
        (keys[from], keys[to]) = (keys[to], keys[from]);
        _focusColumnMenu = column.Key;
        // The announced place counts the selection and order columns, as screen readers do.
        Announcer.Polite(Format(Labels.ColumnMoved, TbStrings.DataGridColumnMoved, column.Heading, LeadCount + to + 1,
            LeadCount + keys.Count));
        await OnColumnOrderAsync(new() { Order = keys }, ControlTelemetry.InputOf(args));
    }

    // The user's pin, if any, over the column's own.
    private ColumnPin PinOf(TbColumnBase<TItem> column) =>
        _pins.TryGetValue(column.Key, out var pin) ? pin : column.Pinned;

    private async Task PinFromMenuAsync(TbColumnBase<TItem> column, ColumnPin pin, MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "pin");
        _pins[column.Key] = pin;
        _focusColumnMenu = column.Key;
        Announcer.Polite(pin switch
        {
            ColumnPin.Start => Format(Labels.PinnedStart, TbStrings.DataGridPinnedStart, column.Heading),
            ColumnPin.End => Format(Labels.PinnedEnd, TbStrings.DataGridPinnedEnd, column.Heading),
            _ => Format(Labels.Unpinned, TbStrings.DataGridUnpinned, column.Heading),
        });

        // Rows draw again only when told, and their cells follow the columns' sides.
        _rowVersion++;
        await StateChangedAsync();
    }

    private async Task ResetWidthsAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "resize");
        _widths = [];
        await StateChangedAsync();
    }

    private static string StartPinStyle(int slot) => $"inset-inline-start: var(--_tb-data-grid-pin-{slot}, 0px)";

    // A sort names its column by key, so two columns with one key would sort and mark each other. Checked as the grid
    // renders, once every column has its parameters, since columns reordered in a loop change one at a time.
    private void CheckColumnKeys()
    {
        if (VirtualizeColumns && _members.Any(member => member is TbColumnGroup<TItem>))
        {
            throw new InvalidOperationException($"A {nameof(TbDataGrid<TItem>)} that virtualizes its columns can't have "
                + $"column groups; leave out {nameof(VirtualizeColumns)} or the {nameof(TbColumnGroup<TItem>)}s.");
        }

        if (_columns.GroupBy(column => column.Key).FirstOrDefault(keys => keys.Count() > 1) is { } clash)
        {
            throw new InvalidOperationException($"{nameof(TbDataGrid<TItem>)} has two columns named \"{clash.Key}\"; " +
                $"give one of them an {nameof(TbColumnBase<TItem>.Id)}.");
        }
    }

    internal void RemoveMember(object member, TbColumnGroup<TItem>? group)
    {
        if (!_disposed && (group?.Members ?? _members).Remove(member))
        {
            TakeColumnsInOrder();
            _sort.KeepOnly(_columns.Contains);
            _applyOnEnter.KeepOnly(_columns.Contains);
            _columnVersion++;
            _rowVersion++;
            StateHasChanged();
        }
    }

    // A column that reads a value made anew on every render reports a change on each one, so the grid renders again
    // for its columns at most once until that render has finished, and sorts its rows again as it does.
    internal void ColumnChanged()
    {
        _columnVersion++;
        _rowVersion++;
        if (!_columnsChanged)
        {
            _columnsChanged = true;
            StateHasChanged();
        }
    }

    // An action joining or leaving an action column, or a measure that fits its actions differently, changes what the
    // column draws, as a column joining the grid does, so the grid renders again even while a render for its columns is
    // still to finish.
    internal void ColumnContentChanged()
    {
        if (!_disposed)
        {
            _columnVersion++;
            _rowVersion++;
            StateHasChanged();
        }
    }

    private async Task AttachAsync()
    {
        var module = await Modules.ImportAsync("./_content/Trailblazor/data-grid.js");
        if (_disposed)
        {
            return;
        }

        // Tests wait for data-ready, so with rows that move it waits for their reordering too.
        var waitForReorder = _createdWaitingForReorder = HandlesMoves && _reorder is null;
        var handle = await module.InvokeAsync<IJSObjectReference?>("createDataGrid", _table, waitForReorder);
        if (handle is not null && _disposed)
        {
            await handle.DisposeHandleAsync();
            return;
        }

        _handle = handle;
        if (handle is not null && waitForReorder && _reorder is not null)
        {
            await handle.InvokeVoidAsync("setReady", true);
        }
        else if (handle is not null && !waitForReorder && _moveEvents is not null && _reorder is null)
        {
            // Rows became movable while createDataGrid ran, and their sortable is still attaching.
            await handle.InvokeVoidAsync("setReady", false);
        }
    }

    // Rows can move once the app handles OnMove, which it may start doing after the first render.
    private async Task AttachReorderAsync()
    {
        _moveEvents = DotNetObjectReference.Create(new SortableEvents(DispatchExceptionAsync, OnRowDragOverAsync,
            OnRowDropAsync, OnRowKeyAsync, OnRowDragOverListAsync, OnRowDropListAsync,
            onTreeDragOver: OnTreeRowDragOverAsync, onTreeDrop: OnTreeRowDropAsync)
            { Name = () => AriaLabel });
        // A grid marked ready before its rows could move isn't ready again until they can.
        if (_handle is not null && !_createdWaitingForReorder)
        {
            await _handle.InvokeVoidAsync("setReady", false);
        }

        var sortable = await Modules.ImportAsync("./_content/Trailblazor/sortable.js");
        var reorder = _disposed ? null
            : await sortable.InvokeAsync<IJSObjectReference?>("attachSortable", _body, _moveEvents,
                "tr[data-part=\"row\"]");
        if (reorder is not null && _disposed)
        {
            await reorder.DisposeHandleAsync();
            return;
        }

        _reorder = reorder;
        if (_handle is not null && !_disposed)
        {
            await _handle.InvokeVoidAsync("setReady", true);
        }
    }

    // Rows that can move count among all the items, which they show in order, so a row's place follows from its page.
    private int Offset => _pageSize is { } size ? (_page - 1) * size : 0;

    // The handles come and go as the grid is sorted, and rows draw again only when told to, so they are told to.
    private void DrawRowsForReorder()
    {
        if (HasMoveHandles != _reorderable)
        {
            _reorderable = HasMoveHandles;
            _rowVersion++;
        }
    }

    private IReadOnlyList<TItem> AllItems => Items as IReadOnlyList<TItem> ?? [.. Items ?? []];

    // Rows are named by their key's id, since a key pressed before the last move shows would name a stale place.
    private int AllIndexOf(string id) => _rows.FindIndex(row => IdOf(row) == id) is >= 0 and var at
        ? AllIndexOf(_rows[at]) : -1;

    private int AllIndexOf(TItem item)
    {
        var key = KeyOf(item);
        var items = AllItems;
        for (var index = 0; index < items.Count; index++)
        {
            if (Equals(KeyOf(items[index]), key))
            {
                return index;
            }
        }

        return -1;
    }

    private Task<MoveCheck> OnRowDragOverAsync(string id, string targetId, bool before) =>
        CanReorder && ItemMover<TItem>.DropIndex(AllIndexOf(id), AllIndexOf(targetId), before) is { } to
            ? Mover.CheckAsync(AllItems, AllIndexOf(id), to, CanMove, MoveListId)
            : Task.FromResult(new MoveCheck(false));

    private Task OnRowDropAsync(string id, string targetId, bool before) =>
        ItemMover<TItem>.DropIndex(AllIndexOf(id), AllIndexOf(targetId), before) is { } to
            ? MoveRowAsync(AllIndexOf(id), to, "pointer") : Task.CompletedTask;

    private Task OnRowKeyAsync(string id, string key) => IsTree ? OnTreeRowKeyAsync(id, key)
        : AllIndexOf(id) is >= 0 and var from && ItemMover<TItem>.TargetOf(key, from, AllItems.Count) is { } to
            ? MoveRowAsync(from, to, "keyboard") : Task.CompletedTask;

    // A move chosen from a row's handle menu names the row's item, which is found where it is now.
    private Task MoveRowAsync(TItem item, int to, string input) => MoveRowAsync(AllIndexOf(item), to, input);

    // The app moves the item in its own list, often in place, so the rows are arranged again, on the page the row
    // went to. A key press keeps focus on the moved row's handle.
    private Task MoveRowAsync(int from, int to, string input) => AnsweredAsync(() => MoveRowCoreAsync(from, to, input));

    private async Task MoveRowCoreAsync(int from, int to, string input)
    {
        if (!CanReorder || from < 0
            || !await Mover.MoveAsync(() => AllItems, from, to, CanMove, OnMove, LabelOf, Labels.RowHandles.Moved,
                MoveListId))
        {
            return;
        }

        Telemetry.Used(TelemetryName, "move", input);
        await ShowMovedRowAsync(AllItems[to], to, follow: input == "keyboard");
    }

    // Goes to the page of the row that moved to index to and draws the rows again; with follow, scrolls to the row and
    // keeps focus on its handle, unless focus is false.
    private async Task ShowMovedRowAsync(TItem moved, int to, bool follow, bool focus = true)
    {
        var page = _pageSize is { } size ? to / size + 1 : 1;
        if (page != _page)
        {
            _page = page;
            await PageChanged.InvokeAsync(_page);
            await StateChangedAsync();
        }

        await RefreshAsync();
        // A row chosen from a menu, or one from another list, isn't drawn until the next render.
        if (follow)
        {
            await NextRenderAsync();
        }

        if (follow && Virtualize && _handle is not null)
        {
            await _handle.InvokeVoidAsync("scrollToRow", IdOf(moved), to);
        }

        if (follow && focus && _reorder is not null)
        {
            await _reorder.InvokeVoidAsync("focusHandle", IdOf(moved));
        }
    }

    // In memory the rows are sorted and paged here; a provider is asked only when the request differs from the last.
    private async Task ShowAsync(bool force, int? pageBefore = null)
    {
        TypeFilters();
        await ClearAllMatchingForNewFiltersAsync();
        if (DataProvider is not null && Virtualize && !IsTree)
        {
            await (VirtualizesGroups ? ShowVirtualGroupsAsync(force) : ReloadVirtualRowsAsync(force));
            return;
        }

        if (DataProvider is null)
        {
            var page = pageBefore ?? _page;
            if (_columns.Count == 0)
            {
                _pageAsked ??= page;
            }

            var closed = ShowOverLoadedChildren(() => Arrange(force));
            if (_page != page && _pageAsked is null)
            {
                await PageChanged.InvokeAsync(_page);
                await StateChangedAsync();
            }

            if (closed)
            {
                await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
            }

            return;
        }

        KeepPrerenderedRows();
        // Wait for the columns' JSON filter types and totals; with no next render, static renders load without totals.
        if (_columns.Count == 0 && (RendererInfo.IsInteractive || _filters.Any(FilterJson.IsUntyped)))
        {
            _showForColumns = true;
            var shown = RendererInfo.IsInteractive && TryShowPrerenderedRows();
            _loading = !shown;
            return;
        }

        if (ProvidesGroups)
        {
            await LoadGroupsAsync(force);
            return;
        }

        var request = new GridRequest((_page - 1) * (_pageSize ?? 0), _pageSize, [.. _sorts])
        {
            Filters = [.. _filters],
            Search = SearchOrNull,
            SearchColumns = SearchedKeys,
            Query = _query,
            Aggregates = Aggregates,
        };
        _columnsAsked = ColumnsKey;
        var asked = $"{request.StartIndex}|{request.Count}|{string.Join(",", _sorts)}|{FiltersKey}|{AggregatesKey}";
        if (!force && asked == _loaded)
        {
            return;
        }

        _loaded = asked;
        _load?.Cancel();
        var load = _load = new CancellationTokenSource();
        _loading = true;
        _failed = false;
        GridResult<TItem>? result = null;
        List<TItem> rows = [];
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            result = await DataProvider(request, load.Token);
            rows = [.. result.Items];
        }
        // A load a newer one replaced ends quietly, even when its provider reports the cancel its own way.
        catch (Exception) when (load.IsCancellationRequested)
        {
            call?.Finish("canceled");
            return;
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            await ShowLoadFailedAsync(exception);
        }
        finally
        {
            if (_load == load)
            {
                _loading = false;
            }
        }

        if (result is null)
        {
            return;
        }

        if (load.IsCancellationRequested)
        {
            call?.Finish("canceled", rows.Count);
            return;
        }

        bool closedRows;
        try
        {
            closedRows = ShowOverLoadedChildren(() => ShowRows(rows));
        }
        catch (RepeatedKeyException clash)
        {
            call?.Finish("failed", failure: clash);
            await ShowLoadFailedAsync(clash);
            return;
        }

        call?.Finish("succeeded", rows.Count);
        _totals = new(result.Totals);
        if (VirtualizesTree)
        {
            // Every top row loads at once, and the lines count the children shown too, so the rows are counted apart.
            _uncounted = false;
            _matched = rows.Count;
        }
        else if (result.TotalCount is { } count)
        {
            _uncounted = false;
            _total = count;
        }
        else
        {
            TakeUncounted(request.StartIndex, rows.Count, result.HasMore);
        }

        if (closedRows)
        {
            await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
            if (load.IsCancellationRequested)
            {
                return;
            }
        }

        // Fewer rows than before can leave the page past the last one, so the last page shows instead.
        if (_page > PageCount)
        {
            await GoToPageAsync(PageCount);
            return;
        }

        if (_total == 0)
        {
            Announcer.Polite(EmptyLabel);
        }
    }

    // An empty page right after the furthest row reached ends the rows there. One past it, as from an old link, only
    // sends the pager back to the page after the furthest, which a load answers in one more step.
    // The rows the count is for: another page size, sort or filter starts it again.
    private string CountKey => $"{_pageSize}|{string.Join(",", _sorts)}|{FiltersKey}";

    private void TakeUncounted(int start, int count, bool hasMore)
    {
        if (!_uncounted || _countedFor != CountKey)
        {
            (_uncounted, _countedFor) = (true, CountKey);
            _reach.Reset();
        }

        _reach.Take(start, count, hasMore);
        _total = _reach.Reached;
    }

    private async Task ShowLoadFailedAsync(Exception exception)
    {
        _failed = true;
        _failure = exception;
        ShowRows([]);
        _totals = [];
        Announcer.Polite(LoadFailedLabel);
        Telemetry.Failed(TelemetryName, AriaLabel, "load", exception);
        await OnLoadFailed.InvokeAsync(exception);
    }

    // Virtualize asks a provider for the rows it draws, so a new sort or filter only tells it to ask again. The first
    // time, it asks of its own accord, once it has measured how many rows it shows.
    private async Task ReloadVirtualRowsAsync(bool force)
    {
        if (!force && _columnsAsked is null)
        {
            _loading = true;
            return;
        }

        _columnsAsked = ColumnsKey;
        var asked = VirtualLoadKey;
        if (!force && asked == _loaded)
        {
            return;
        }

        // A groups load from before the grid stopped grouping mustn't show its groups over these rows.
        _load?.Cancel();
        _load = null;
        _loaded = asked;
        _loading = true;
        if (_virtualize is not null)
        {
            await _virtualize.RefreshDataAsync();
        }
    }

    // In-memory rows sort and page again only when something that orders them changed, not on every parent render.
    private void Arrange(bool force)
    {
        var versions = ItemsVersion;
        if (!force && ArrangedFor(versions).Equals(_arrangedFor))
        {
            return;
        }

        List<TItem> arranged;
        List<GridLine>? lines = null;
        if (!IsTree)
        {
            arranged = Arranged().ToList();
            // Without groups each row is a line of its own, so a paged grid builds only its page's lines.
            if (_pageSize is null || AppliedGroups.Any())
            {
                lines = Lines(arranged);
            }
        }
        else
        {
            (arranged, lines) = TreeLines();
        }

        _totals = TotalsOf(arranged);
        _matchedItems = arranged;
        _matched = arranged.Count;
        _total = lines?.Count ?? arranged.Count;
        // A virtualized row shows its place among the lines, which may have moved, so the rows draw again.
        if (Virtualize)
        {
            _rowVersion++;
        }

        _page = Math.Min(_page, PageCount);
        if (_pageSize is { } size)
        {
            var first = (_page - 1) * size;
            ShowLines(lines is null
                ? [.. arranged.Skip(first).Take(size).Select((row, at) => new GridLine(row, first + at))]
                : [.. lines.Skip(first).Take(size)]);
        }
        else
        {
            ShowLines(lines ?? Lines(arranged));
        }
        _arrangedFor = ArrangedFor(versions);
    }

    private int? ItemsCount => Items?.TryGetNonEnumeratedCount(out var count) == true ? count : null;

    // RefreshAsync records the count, so the same collection with another count was changed in place without it, and
    // the rows are stale. It warns once, not on every render after. A RowVersion follows such changes by itself.
    private void WarnIfChangedInPlace()
    {
        var count = ItemsCount;
        if (!_warnedInPlace && RowVersion is null && Items is not null && ReferenceEquals(Items, _itemsSeen)
            && count != _itemsCountSeen)
        {
            _warnedInPlace = true;
            Services.GetService<ILogger<TbDataGrid<TItem>>>()?.GridItemsChangedInPlace(
                AriaLabel ?? nameof(TbDataGrid<TItem>), count, _itemsCountSeen);
        }

        (_itemsSeen, _itemsCountSeen) = (Items, count);
    }

    // A row's own data can be private, so only its RowLabel names it, and a key only when it's text or a value, as
    // its data-key already shows; by default the key is the item itself. Where the two sit in a list says nothing
    // private, so a large grid's rows can be found whatever the key.
    private RepeatedKeyException SameKey(object key, TItem first, TItem second, string fix,
        (IEnumerable<TItem> Items, string Name)? among = null)
    {
        var places = among is { } list
            ? list.Items.Select((item, at) => (item, at)).Where(pair => Equals(KeyOf(pair.item), key)).Take(2).ToList()
            : [];
        // When both rows are found in the list, the labels follow its order, so each name sits beside its own index.
        if (places.Count == 2)
        {
            (first, second) = (places[0].item, places[1].item);
        }

        return new(key, $"{nameof(TbDataGrid<TItem>)} has two rows with the same key"
            + (key is string or IFormattable ? $" ({Convert.ToString(key, CultureInfo.InvariantCulture)})" : "")
            + (RowLabel is null ? "" : $": \"{RowLabel(first)}\" and \"{RowLabel(second)}\"")
            + (places.Count == 2 ? $", at indexes {places[0].at} and {places[1].at} in {among!.Value.Name}" : "")
            + $". {fix}");
    }

    private RepeatedKeyException SameTreeKey(object key, TItem first, TItem second,
        (IEnumerable<TItem> Items, string Name) among) =>
        SameKey(key, first, second, $"If both are the same row, it's listed twice, under two parents or under itself; "
            + $"check the items and what {nameof(ChildrenSelector)} or {nameof(LoadChildren)} returns. Otherwise, give "
            + $"the grid a {nameof(KeySelector)} that gives each item a different key.", among);

    private object ArrangedFor(int versions) => (Items, _sorts, (_filters, Searched, SearchedIn, _query),
        (_groups, ExpandedGroupLevels), _page, _pageSize, _columnVersion,
        (GroupTotals && HasTotals, GroupTemplate is null), _treeVersion, versions);

    // One value that changes when any item's RowVersion does, a tree's children included, read only when the grid has
    // one. An item met twice, as under two parents, is read once, so a tree that holds itself can't loop.
    private int ItemsVersion
    {
        get
        {
            if (RowVersion is null || Items is null)
            {
                return 0;
            }

            var versions = new HashCode();
            HashSet<object> read = [];
            void Add(IEnumerable<TItem> items)
            {
                foreach (var item in items.Where(item => read.Add(KeyOf(item))))
                {
                    versions.Add(RowVersion(item));
                    if (ChildrenOf(item) is { } children)
                    {
                        Add(children);
                    }
                }
            }

            Add(Items);
            return versions.ToHashCode();
        }
    }

    // A tree grid's lines, where each open row's children follow it. The rows that match the filters are counted and
    // totaled at every level.
    private (List<TItem> Matched, List<GridLine> Lines) TreeLines(List<TItem>? providerRows = null)
    {
        // A provider filtered its rows itself, and the children under them show as they loaded.
        var filtering = providerRows is null && Filtering;
        if (!Equals(_closedWhileFilteredFor, (_filters, Searched, SearchedIn, _query)))
        {
            _closedWhileFilteredFor = (_filters, Searched, SearchedIn, _query);
            _closedWhileFiltered.Clear();
        }

        List<TItem> matched = [];
        List<GridLine> lines = [];
        _shownOpen.Clear();
        void Add(List<TreeNode> nodes, int level, int parent)
        {
            for (var at = 0; at < nodes.Count; at++)
            {
                var node = nodes[at];
                var key = KeyOf(node.Item);
                var mayLoad = MayLoadChildren(node.Item);
                bool? open = node.Children.Count == 0 && !mayLoad ? null
                    : filtering && !mayLoad ? !_closedWhileFiltered.Contains(key) : _openParents.ContainsKey(key);
                var index = lines.Count;
                var place = new TreePlace(level, at + 1, nodes.Count, open, Virtualize ? parent : -1,
                    _childLoads.ContainsKey(key));
                lines.Add(new(node.Item, index, Tree: place));
                if (open == true)
                {
                    _shownOpen.Add(key);
                    Add(node.Children, level + 1, index);
                }
            }
        }

        Add(TreeOf(providerRows is null ? Matcher(filtered: true) : _ => true, matched, providerRows), 1, -1);
        return (matched, lines);
    }

    // A tree row with the rows under it that show: all of them, or with filters, those that match or have matches
    // under them.
    private sealed record TreeNode(TItem Item, List<TreeNode> Children);

    // Walks the whole tree, so every row's parent is known and a key seen twice, as in a row under itself, is caught.
    // A provider's rows stay in the order it gave them; their children sort as Items do.
    private List<TreeNode> TreeOf(Func<TItem, bool> matches, List<TItem> matched, List<TItem>? providerRows = null)
    {
        _parentOf.Clear();
        _treeItems.Clear();
        List<TreeNode> Level(IEnumerable<TItem> items, bool top, TItem parent)
        {
            List<TreeNode> nodes = [];
            foreach (var item in top && providerRows is not null ? items : Sorted(items))
            {
                var key = KeyOf(item);
                if (!_treeItems.TryAdd(key, item))
                {
                    throw SameTreeKey(key, _treeItems[key], item, providerRows is null ? (Items ?? [], nameof(Items))
                        : (providerRows, "the rows the provider returned"));
                }

                if (!top)
                {
                    _parentOf[key] = parent;
                }

                var match = matches(item);
                if (match)
                {
                    matched.Add(item);
                }

                var children = Level(ChildrenOf(item) ?? [], top: false, item);
                if (match || children.Count > 0)
                {
                    nodes.Add(new(item, children));
                }
            }

            return nodes;
        }

        return Level(providerRows ?? Items ?? [], top: true, default!);
    }

    private static IEnumerable<TItem> Flattened(List<TreeNode> nodes) =>
        nodes.SelectMany(node => Flattened(node.Children).Prepend(node.Item));

    // Returns the rows the app opened whose children LoadChildren has yet to load.
    private List<TItem> TakeOpenParentsFromParent(out bool changed)
    {
        changed = !ReferenceEquals(ExpandedParents, _openParentsFromParent);
        if (!changed)
        {
            return [];
        }

        _openParentsFromParent = ExpandedParents;
        _openParents.Clear();
        foreach (var item in ExpandedParents ?? [])
        {
            _openParents[KeyOf(item)] = item;
        }

        // A row the app closes while its children load cancels them, as a click does.
        foreach (var (key, loading) in _childLoads)
        {
            if (!_openParents.ContainsKey(key))
            {
                loading.Cancel.Cancel();
            }
        }

        _treeVersion++;
        return [.. _openParents.Values.Where(MayLoadChildren)];
    }

    private async Task ToggleChildrenAsync(TItem item, MouseEventArgs args)
    {
        var key = KeyOf(item);
        // A row whose children haven't loaded opens as it would with no filter, so that it loads them.
        var filtering = DataProvider is null && Filtering && !MayLoadChildren(item);
        bool open;
        if (filtering)
        {
            open = _closedWhileFiltered.Remove(key);
            if (!open)
            {
                _closedWhileFiltered.Add(key);
            }
        }
        else
        {
            open = !_openParents.Remove(key);
            if (open)
            {
                _openParents[key] = item;
            }
        }

        Telemetry.Clicked(TelemetryName, args, open ? "expand" : "collapse");
        // A row closed only while filters apply stays open without them, so its children go on loading.
        if (!open && !filtering && _childLoads.TryGetValue(key, out var loading))
        {
            loading.Cancel.Cancel();
        }

        ArrangeTree();
        if (!filtering)
        {
            await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
        }

        if (open)
        {
            await LoadChildrenOfAsync(item);
        }
    }

    // Loads an open row's children the first time it opens. A row closed while they load cancels them, and a failed
    // load closes the row, so opening it tries again. A second call waits for the load already running, or starts a
    // new one once a canceled load has ended.
    private async Task LoadChildrenOfAsync(TItem item)
    {
        var key = KeyOf(item);
        while (_childLoads.TryGetValue(key, out var running))
        {
            await running.Done.Task;
            if (!running.Cancel.IsCancellationRequested)
            {
                return;
            }
        }

        if (!_disposed && MayLoadChildren(item) && _openParents.ContainsKey(key))
        {
            await LoadChildrenNowAsync(key, item);
        }
    }

    /// <summary>Loads a row's children again with <see cref="LoadChildren"/>, such as after the app added or deleted
    /// one on the server. The old ones stay in view until the new ones come, and the rows open among them stay open. A
    /// load that fails is announced and raised on <see cref="OnLoadFailed"/>, and the old children stay. A row whose
    /// children haven't loaded doesn't change.</summary>
    public async Task ReloadChildrenAsync(TItem item)
    {
        var key = KeyOf(item);
        // A load that is already running may have started before the change.
        while (_childLoads.TryGetValue(key, out var running))
        {
            await running.Done.Task;
        }

        // A row on another page of a provider's isn't among the tree's items.
        if (!_disposed && _loadedChildren.ContainsKey(key))
        {
            await LoadChildrenNowAsync(key, _treeItems.GetValueOrDefault(key, item));
        }
    }

    // The row a child was deleted from can itself be gone once the grid has refreshed.
    private Task ReloadParentAsync(TItem parent) =>
        _treeItems.ContainsKey(KeyOf(parent)) ? ReloadChildrenAsync(parent) : Task.CompletedTask;

    private async Task LoadChildrenNowAsync(object key, TItem item)
    {
        if (LoadChildren is not { } load)
        {
            return;
        }

        var old = _loadedChildren.GetValueOrDefault(key);
        using var cancel = new CancellationTokenSource();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _childLoads[key] = (cancel, done);
        ArrangeTree();
        StateHasChanged();
        var call = Telemetry.StartCall(TelemetryName, "load");
        var closedHidden = false;
        Exception? failure = null;
        try
        {
            List<TItem> children = [.. await load(item, cancel.Token)];
            if (!cancel.IsCancellationRequested)
            {
                ThrowIfTaken(item, children);
                closedHidden = TakeFromOtherRows(key, [.. children.Select(KeyOf)]);
                _loadedChildren[key] = children;
                // The same items may have changed in place.
                _rowVersion++;
                closedHidden |= ShowOverLoadedChildren(ArrangeTree);
            }

            call?.Finish(cancel.IsCancellationRequested ? "canceled" : "succeeded", children.Count);
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            call?.Finish("canceled");
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            // The app's own code, such as a column's sort, may have refused children the row already holds.
            if (old is null)
            {
                _openParents.Remove(key);
                _loadedChildren.Remove(key);
            }
            else if (_loadedChildren.ContainsKey(key))
            {
                _loadedChildren[key] = old;
            }

            Announcer.Polite(LoadFailedLabel);
            Telemetry.Failed(TelemetryName, AriaLabel, "load", exception);
            failure = exception;
        }
        finally
        {
            _childLoads.Remove(key);
            // A row closed while its children loaded again has old ones, so it loads them when it next opens.
            if (cancel.IsCancellationRequested)
            {
                _loadedChildren.Remove(key);
            }

            done.SetResult();
        }

        // Raised once the load has ended, since the app's handler may load the children again.
        if (failure is not null)
        {
            await OnLoadFailed.InvokeAsync(failure);
        }

        if (closedHidden || (failure is not null && old is null))
        {
            await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
        }

        if (!_disposed)
        {
            ArrangeTree();
            StateHasChanged();
        }
    }

    // Children stay loaded, so a row that has moved since can be both among them and among the new rows. The new rows
    // win: each row that had it as a child closes, and loads its children again when it next opens. Returns whether any
    // closed.
    private bool ShowOverLoadedChildren(Action show)
    {
        var closed = false;
        while (true)
        {
            try
            {
                show();
                return closed;
            }
            catch (RepeatedKeyException clash)
            {
                if (!ForgetChildrenWith(clash.Key))
                {
                    throw;
                }

                closed = true;
            }
        }
    }

    // A child can't be the row itself, a row above it, a top row or another of the children. Checked before the grid
    // changes anything, so a refused load leaves every row as it was.
    private void ThrowIfTaken(TItem parent, List<TItem> children)
    {
        var taken = _treeItems.Where(row => !_parentOf.ContainsKey(row.Key)).ToDictionary();
        taken[KeyOf(parent)] = parent;
        for (var at = parent; _parentOf.TryGetValue(KeyOf(at), out var above); at = above)
        {
            taken[KeyOf(above)] = above;
        }

        foreach (var child in children)
        {
            if (!taken.TryAdd(KeyOf(child), child))
            {
                throw SameTreeKey(KeyOf(child), taken[KeyOf(child)], child, (children, "the loaded children"));
            }
        }
    }

    // Data can change between two loads, so other rows may still hold children that have moved to this one. This load
    // is the newer one, so an open row loses just those, and one that doesn't show open loads all its children again
    // when it next opens. Returns whether any closed for that.
    private bool TakeFromOtherRows(object parent, HashSet<object> keys)
    {
        var closed = false;
        foreach (var (at, children) in _loadedChildren.Where(loaded => !Equals(loaded.Key, parent)).ToList())
        {
            if (children.RemoveAll(child => keys.Contains(KeyOf(child))) > 0 && !_shownOpen.Contains(at))
            {
                _loadedChildren.Remove(at);
                closed |= _openParents.Remove(at);
            }
        }

        return closed;
    }

    // Closes each row whose loaded children hold the key. Returns whether any did.
    private bool ForgetChildrenWith(object key)
    {
        List<object> parents = [.. _loadedChildren.Where(loaded => loaded.Value.Exists(child =>
            Equals(KeyOf(child), key))).Select(loaded => loaded.Key)];
        foreach (var parent in parents)
        {
            _loadedChildren.Remove(parent);
            _openParents.Remove(parent);
        }

        return parents.Count > 0;
    }

    // A tree row under closed rows is shown before the grid goes to it.
    private async Task<bool> OpenParentsOfAsync(TItem item)
    {
        var filtering = DataProvider is null && Filtering;
        var opened = false;
        var key = KeyOf(item);
        while (_parentOf.TryGetValue(key, out var parent))
        {
            key = KeyOf(parent);
            opened |= filtering ? _closedWhileFiltered.Remove(key) : _openParents.TryAdd(key, parent);
        }

        if (!opened)
        {
            return false;
        }

        ArrangeTree();
        if (!filtering)
        {
            await ExpandedParentsChanged.InvokeAsync([.. _openParents.Values]);
        }

        return true;
    }

    // Each group starts with its heading; an open group then lists its inner groups, or its rows in their sorted
    // order. Groups sort by their first row's value, not their key, since a formatted column's key is text.
    private List<GridLine> Lines(List<TItem> arranged)
    {
        var groups = AppliedGroups.ToList();
        List<GridLine> lines = [];
        void Add(IEnumerable<TItem> items, int level, GroupKey? outer)
        {
            if (level == groups.Count)
            {
                lines.AddRange(items.Select(item => new GridLine(item, lines.Count)));
                return;
            }

            var column = groups[level];
            foreach (var group in GroupsOf(items, column))
            {
                var key = new GroupKey(outer, column.Key, group.Key);
                var open = IsGroupOpen(key);
                // A template gets every column's totals, whichever are shown.
                var totals = GroupTemplate is not null || GroupTotals && HasTotals && open ? TotalsOf([.. group]) : null;
                var shared = column.GroupValueOf(group.First());
                var heading = new GroupHeading(key, level + 1, column.Heading, column.TextOf(shared), group.Count(), open,
                    Totals: totals, Shared: shared);
                lines.Add(new(default!, lines.Count, heading));
                if (open)
                {
                    Add(group, level + 1, key);
                    if (GroupTotals && HasTotals && totals is not null)
                    {
                        lines.Add(new(default!, lines.Count, Totals: new(heading, totals)));
                    }
                }
            }
        }

        Add(arranged, 0, null);
        return lines;
    }

    // A column's groups, in the order they show: by their first row's value, turned around when the column is
    // sorted descending.
    private IEnumerable<IGrouping<object?, TItem>> GroupsOf(IEnumerable<TItem> items, TbColumnBase<TItem> column)
    {
        var grouped = items.GroupBy(column.GroupKeyOf);
        var descending = _sorts.Any(sort => sort.Column == column.Key && sort.Direction == SortDirection.Descending);
        Func<IGrouping<object?, TItem>, object?> value = group => column.GroupValueOf(group.First());
        return descending ? grouped.OrderByDescending(value, Comparer<object?>.Default)
            : grouped.OrderBy(value, Comparer<object?>.Default);
    }

    // The rows in the order a grouped grid shows them, with the rows of closed groups too.
    private IEnumerable<TItem> GroupedOrder(IEnumerable<TItem> items, List<TbColumnBase<TItem>> groups, int level) =>
        level == groups.Count ? items
            : GroupsOf(items, groups[level]).SelectMany(group => GroupedOrder(group, groups, level + 1));

    private int PlaceOf(List<GridLine> lines, object key) =>
        lines.FindIndex(line => line.IsRow && Equals(KeyOf(line.Item), key)) is var at and >= 0
            ? lines[at].Index : -1;

    // A row in a closed group is shown before the grid goes to it.
    private bool OpenGroupsOf(TItem item)
    {
        GroupKey? key = null;
        var opened = false;
        foreach (var column in AppliedGroups)
        {
            key = new(key, column.Key, column.GroupKeyOf(item));
            if (!IsGroupOpen(key))
            {
                FlipGroup(key);
                opened = true;
            }
        }

        if (opened)
        {
            Arrange(force: true);
        }

        return opened;
    }

    private bool IsGroupOpen(GroupKey key) =>
        (DepthOf(key) <= _openGroupLevels) != _toggledGroups.Contains(key);

    private void FlipGroup(GroupKey key)
    {
        if (!_toggledGroups.Remove(key))
        {
            _toggledGroups.Add(key);
        }
    }

    private void StartGroups()
    {
        _openGroupLevels = ExpandedGroupLevels ?? int.MaxValue;
        _toggledGroups.Clear();
        _openGroups.Clear();
        ForgetGroupContents();
    }

    /// <summary>Opens every group, at every level. With a <see cref="DataProvider"/>, it opens only the groups already
    /// loaded, so it never asks the provider for every group's rows. Does nothing when the grid isn't
    /// grouped.</summary>
    public Task ExpandAllGroupsAsync() => SetAllGroupsAsync(true);

    /// <summary>Closes every group, at every level, and cancels the ones still loading. Does nothing when the grid
    /// isn't grouped.</summary>
    public Task CollapseAllGroupsAsync() => SetAllGroupsAsync(false);

    private async Task SetAllGroupsAsync(bool open)
    {
        if (!AppliedGroups.Any())
        {
            return;
        }

        if (!ProvidesGroups)
        {
            _openGroupLevels = open ? int.MaxValue : 0;
            _toggledGroups.Clear();
        }
        else if (open)
        {
            _openGroups.UnionWith(_groupContents.Where(group => !group.Value.Old).Select(group => group.Key));
        }
        else
        {
            _openGroups.Clear();
            CancelGroupLoads();
        }

        // As in LoadGroupsAsync, the page is left alone until a provider's first groups arrive.
        if (!ProvidesGroups || _topGroups.Count > 0)
        {
            await ShowGroupsAsync();
        }

        StateHasChanged();
    }

    // Closing groups can take away the page the grid is on.
    private async Task ShowGroupsAsync()
    {
        var page = _page;
        if (ProvidesGroups)
        {
            ShowProviderGroups();
        }
        else
        {
            Arrange(force: true);
        }

        if (_page != page)
        {
            await PageChanged.InvokeAsync(_page);
            await StateChangedAsync();
        }
    }

    private async Task GroupFromMenuAsync(TbColumnBase<TItem> column, bool grouping, MouseEventArgs args)
    {
        await GroupByAsync(grouping ? [.. _groups, column.Key] : [.. _groups.Where(key => key != column.Key)],
            ControlTelemetry.InputOf(args));
        Announcer.Polite(grouping ? Format(Labels.GroupedBy, TbStrings.DataGridGroupedBy, column.Heading)
            : Format(Labels.UngroupedBy, TbStrings.DataGridUngroupedBy, column.Heading));
    }

    // Groups nest in the order the user picks them.
    private async Task GroupByAsync(IReadOnlyList<string> keys, string? input)
    {
        Telemetry.Used(TelemetryName, "group", input);
        _groups = [.. keys];
        StartGroups();
        var pageMoved = _page != 1;
        _page = 1;
        var show = ShowAsync(force: false);
        await GroupsChanged.InvokeAsync(_groups);
        if (pageMoved)
        {
            await PageChanged.InvokeAsync(1);
        }

        await StateChangedAsync();

        await show;
    }

    // Columns report their changes after the grid renders, so their rows sort again as it next renders, once for all.
    private void ArrangeForColumns()
    {
        if (DataProvider is null)
        {
            TypeFilters();
            // A group's columns join a render after the ones beside it, so each render starts from the page asked for.
            _page = _pageAsked ?? _page;
            Arrange(force: false);
        }
    }

    // Selection follows a row by its key, so no two rows may share one. A row that isn't shown has no element, so its
    // reference is dropped before anything can scroll to it.
    private void ShowRows(List<TItem> rows)
    {
        if (IsTree && DataProvider is not null)
        {
            _providerRows = rows;
            ShowProviderTree();
            return;
        }

        ShowLines([.. rows.Select((row, at) => new GridLine(row, Offset + at))]);
    }

    // A provider's rows are the top of the tree, as it sorted, filtered and paged them, with the children loaded so far
    // under the open ones.
    private void ShowProviderTree()
    {
        ShowLines([.. TreeLines(_providerRows).Lines.Select(line => line with { Index = Offset + line.Index })]);
        if (VirtualizesTree)
        {
            _total = _lines.Count;
        }
    }

    // A virtualized tree asks the provider for every top row at once, as a grid without pages does, and Virtualize
    // draws them and the open rows' children from memory.
    private bool VirtualizesTree => Virtualize && DataProvider is not null && IsTree;

    private void ArrangeTree()
    {
        if (DataProvider is null)
        {
            Arrange(force: true);
        }
        else
        {
            ShowProviderTree();
        }
    }

    private void ShowLines(List<GridLine> lines)
    {
        List<TItem> rows = [.. lines.Where(line => line.IsRow).Select(line => line.Item)];
        var shown = rows.Select(KeyOf).ToHashSet();
        if (shown.Count != rows.Count)
        {
            var clash = rows.GroupBy(KeyOf).First(group => group.Count() > 1);
            throw SameKey(clash.Key, clash.First(), clash.ElementAt(1), $"Give the grid a {nameof(KeySelector)} that "
                + "gives each item a different key, such as its id.",
                Items is null ? (rows, "the rows the provider returned") : (Items, nameof(Items)));
        }

        // Rows added to a batch grid keep their handlers and ids too, though they aren't among the items.
        shown.UnionWith(_added.Keys);

        _rows = rows;
        _lines = lines;
        TakeReloadedItems(rows);
        _rowClick.KeepOnly(shown.Contains);
        _rowExtend.KeepOnly(shown.Contains);
        _choose.KeepOnly(shown.Contains);
        _toggleDetail.KeepOnly(shown.Contains);
        _deleteRow.KeepOnly(shown.Contains);
        if (_deleteRefused is { } refusal && !shown.Contains(refusal.Key))
        {
            _deleteRefused = null;
        }
        _toggleChildren.KeepOnly(shown.Contains);
        _startEdit.KeepOnly(cell => shown.Contains(cell.Item1) && _columns.Contains(cell.Item2));
        var groups = lines.Where(line => line.Group is not null).Select(line => line.Group!.Key).ToHashSet();
        _toggleGroup.KeepOnly(groups.Contains);
        _ids.Keep(shown);
        foreach (var gone in _rowRefs.Keys.Where(key => !shown.Contains(key)).ToList())
        {
            _rowRefs.Remove(gone);
        }
    }

    private IEnumerable<TItem> Arranged(bool filtered = true) => Sorted(filtered && Filtering
        ? (Items ?? []).Where(Matcher(filtered)) : Items ?? []);

    // Each column's filters apply in order, each joined to those before it, and a row must meet every column's. The
    // search text must show in one of the shown filterable columns, and the row must match the query.
    private Func<TItem, bool> Matcher(bool filtered)
    {
        var columns = filtered ? AppliedFilters.GroupBy(applied => applied.Column).ToList() : [];
        var query = filtered && _query is not null ? QueryMatcher(_query) : null;
        var search = filtered ? Searched : "";
        var searched = search.Length == 0 ? [] : SearchedColumns.ToList();
        return item => columns.All(filters =>
        {
            var value = filters.Key.FilterValueOf(item);
            bool Meets(GridFilter filter) => FilterMatch.Matches(value, () => filters.Key.TextOf(value), filter);
            return filters.Skip(1).Aggregate(Meets(filters.First().Filter), (before, next) =>
                next.Filter.Join == FilterJoin.Or ? before || Meets(next.Filter) : before && Meets(next.Filter));
        }) && (search.Length == 0 || searched.Any(column =>
            FilterMatch.Contains(column.TextOf(column.FilterValueOf(item)) ?? "", search)))
            && (query is null || query(item));
    }

    private IEnumerable<TItem> Sorted(IEnumerable<TItem> items)
    {
        IOrderedEnumerable<TItem>? sorted = null;
        foreach (var sort in _sorts)
        {
            if (_columns.FirstOrDefault(column => column.Key == sort.Column) is not { CanSort: true } column)
            {
                continue;
            }

            Func<TItem, object?> key = column.SortValueOf;
            sorted = (sorted, sort.Direction) switch
            {
                (null, SortDirection.Ascending) => items.OrderBy(key, Comparer<object?>.Default),
                (null, _) => items.OrderByDescending(key, Comparer<object?>.Default),
                (_, SortDirection.Ascending) => sorted.ThenBy(key, Comparer<object?>.Default),
                _ => sorted.ThenByDescending(key, Comparer<object?>.Default),
            };
        }

        return sorted ?? items;
    }

    // Firefox leaves Shift off the click that Enter or Space makes, so the key says whether Shift is held.
    private void OnSortKeyDown(KeyboardEventArgs args) => _sortKeyHasShift = args.ShiftKey && args.Key is "Enter" or " ";

    private async Task SortAsync(TbColumnBase<TItem> column, MouseEventArgs args)
    {
        // A pointer's click has a detail, so a key let go elsewhere doesn't carry over to it.
        var shifted = args.ShiftKey || (_sortKeyHasShift && args.Detail == 0);
        _sortKeyHasShift = false;
        // A modified click on a sort link opens it in a new tab or window, so this tab's grid stays as it is.
        if (StateHref is not null && (shifted || args.CtrlKey || args.MetaKey || args.AltKey))
        {
            return;
        }

        Telemetry.Clicked(TelemetryName, args, "sort");
        await ApplySortsAsync(column, NextSorts(column, adding: shifted));
    }

    // The menu's items aren't links like the header's sort, so with a StateHref the grid goes to the address itself.
    private async Task SortFromMenuAsync(TbColumnBase<TItem> column, SortDirection? direction, MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "sort");
        await ApplySortsAsync(column, direction is { } way ? [new(column.Key, way)]
            : [.. _sorts.Where(sort => sort.Column != column.Key)]);
        if (StateHref is not null)
        {
            Navigation.NavigateTo(StateHref(CurrentState));
        }
    }

    private async Task ApplySortsAsync(TbColumnBase<TItem> column, List<GridSort> sorts)
    {
        _sorts = sorts;
        var pageMoved = _page != 1;
        _page = 1;
        // The load starts before the app hears of the change, so a handler that waits can't leave the table looking
        // loaded while the new rows are still on their way.
        var show = ShowAsync(force: false);
        await SortsChanged.InvokeAsync(_sorts);
        if (pageMoved)
        {
            await PageChanged.InvokeAsync(1);
        }

        await StateChangedAsync();

        Announcer.Polite(_sorts.FirstOrDefault(sort => sort.Column == column.Key) is not { } now
            ? Format(Labels.Unsorted, TbStrings.DataGridUnsorted, column.Heading)
            : now.Direction == SortDirection.Ascending
                ? Format(Labels.SortedAscending, TbStrings.DataGridSortedAscending, column.Heading)
                : Format(Labels.SortedDescending, TbStrings.DataGridSortedDescending, column.Heading));
        await show;
    }

    // Replaces a page asked for earlier that is still waiting for the columns.
    private void TakePage(int page)
    {
        _page = page;
        _pageAsked = null;
    }

    private async Task GoToPageAsync(int page)
    {
        TakePage(Math.Clamp(page, 1, PageCount));
        var show = ShowAsync(force: false);
        await PageChanged.InvokeAsync(_page);
        await StateChangedAsync();
        await show;
    }

    // Code moves the page too, as ScrollToAsync does, so only the pager's moves count as the user's. Focus stays on
    // the pager, so the rows it now shows are read out.
    private Task PageFromPagerAsync(int page) => AnsweredAsync(async () =>
    {
        Telemetry.Used(TelemetryName, "page");
        await GoToPageAsync(page);
        AnnouncePageRange();
    });

    private Task ChangePageSizeAsync(int size) => AnsweredAsync(async () =>
    {
        await SetPageSizeAsync(size);
        AnnouncePageRange();
    });

    // A move that a newer one overtook leaves its read-out to the newer one, whose load is still running.
    private void AnnouncePageRange()
    {
        if (!_failed && !_loading && _pageSize is { } size && _total > 0)
        {
            Announcer.Polite(PageRangeText(size));
        }
    }

    private async Task SetPageSizeAsync(int size)
    {
        Telemetry.Used(TelemetryName, "set_page_size");
        _pageSize = size;
        _page = 1;
        var show = ShowAsync(force: false);
        await PageSizeChanged.InvokeAsync(size);
        await PageChanged.InvokeAsync(1);
        await StateChangedAsync();
        await show;
        // The picker isn't a link, so the grid navigates to the new size's address itself, as a link would.
        if (StateHref is not null)
        {
            Navigation.NavigateTo(StateHref(CurrentState));
        }
    }

    // A plain click sorts by the column alone, then turns it around, then stops; adding keeps the other sorts.
    private List<GridSort> NextSorts(TbColumnBase<TItem> column, bool adding)
    {
        var at = _sorts.FindIndex(sort => sort.Column == column.Key);
        List<GridSort> sorts = [.. _sorts];
        if (!adding && !(at == 0 && _sorts.Count == 1))
        {
            sorts.Clear();
            at = -1;
        }

        if (at < 0)
        {
            sorts.Add(new(column.Key, SortDirection.Ascending));
        }
        else if (sorts[at].Direction == SortDirection.Ascending)
        {
            sorts[at] = sorts[at] with { Direction = SortDirection.Descending };
        }
        else
        {
            sorts.RemoveAt(at);
        }

        return sorts;
    }

    private string SortLink(TbColumnBase<TItem> column) =>
        StateHref!(CurrentState with { Sorts = NextSorts(column, adding: false), Page = 1 });

    private string PageLink(int page) => StateHref!(CurrentState with { Page = page });

    private GridState CurrentState => new()
    {
        Sorts = [.. _sorts],
        Filters = [.. _filters],
        Search = SearchOrNull,
        Query = _query,
        Groups = [.. _groups],
        Page = _page,
        PageSize = _pageSize,
        ColumnWidths = new Dictionary<string, double>(_widths),
        ColumnOrder = [.. _order],
        HiddenColumns = [.. _hidden],
        PinnedColumns = new Dictionary<string, ColumnPin>(_pins),
    };

    private Task StateChangedAsync() => StateChanged.InvokeAsync(CurrentState);

    // A virtualized grid has no pages, so a state's page and page size don't apply to it. A tree of Items can't page
    // either, so it ignores the page size, which would turn paging on.
    private void TakeState(GridState state)
    {
        TakeSorts(state.Sorts);
        TakeFilters(state.Filters);
        _searchText = state.Search ?? "";
        _query = state.Query;
        TakeGroups(state.Groups);
        TakePage(Virtualize ? 1 : Math.Max(1, state.Page));
        _pageSize = !Virtualize && !(IsTree && DataProvider is null) && state.PageSize is > 0 ? state.PageSize : null;
        if (!GridState.SameEntries(state.ColumnWidths, _widths))
        {
            _widths = new(state.ColumnWidths);
        }

        if (!state.ColumnOrder.SequenceEqual(_order))
        {
            _order = [.. state.ColumnOrder];
            _rowVersion++;
        }

        // A saved state can hold a side ColumnPin doesn't define, which would leave its column on no side at all.
        Dictionary<string, ColumnPin> pins = new(state.PinnedColumns.Where(pin => Enum.IsDefined(pin.Value)));
        if (!GridState.SameEntries(pins, _pins))
        {
            _pins = pins;
            _rowVersion++;
        }

        if (!state.HiddenColumns.SequenceEqual(_hidden))
        {
            var shownAgain = _hidden.Except(state.HiddenColumns).ToList();
            _hidden = [.. state.HiddenColumns];
            _rowVersion++;
            ArrangeColumns();
            var unmeasured = shownAgain.FirstOrDefault(key => !_widths.ContainsKey(key)
                && _columns.Any(column => column.Key == key));
            if (ResizableColumns && _widths.Count > 0 && unmeasured is not null)
            {
                _measureColumn = unmeasured;
            }
        }
    }

    // When a binding passes the grid's own sorts, filters or groups back, the grid keeps its own, so the rows aren't
    // arranged again for nothing and groups the user closed stay closed.
    private void TakeSorts(IReadOnlyList<GridSort> sorts)
    {
        if (!sorts.SequenceEqual(_sorts))
        {
            _sorts = [.. sorts];
        }
    }

    private string? SearchOrNull => Searched.Length == 0 ? null : Searched;

    private IEnumerable<TbColumnBase<TItem>> SearchedColumns => _shownColumns.Where(column => column.CanFilter);

    private List<string> SearchedKeys => [.. SearchedColumns.Select(column => column.Key)];

    // The same however the columns are ordered, so moving one doesn't search again.
    private string SearchedIn => Searched.Length == 0 ? ""
        : string.Join(",", SearchedKeys.Order(StringComparer.Ordinal));

    private void TakeFilters(IReadOnlyList<GridFilter> filters)
    {
        if (!filters.SequenceEqual(_filters))
        {
            _filters = [.. filters];
            ForgetClosedDrafts();
        }
    }

    private void TakeGroups(IReadOnlyList<string> groups)
    {
        if (!groups.SequenceEqual(_groups))
        {
            _groups = [.. groups];
            StartGroups();
        }
    }

    // Filters read back from JSON take their columns' types once the columns are known. Until then, or when a filter's
    // column is gone, they stay as they are and the list isn't replaced, so the rows aren't arranged again.
    private void TypeFilters()
    {
        if (!_filters.Any(FilterJson.IsUntyped))
        {
            return;
        }

        List<GridFilter> typed = [.. _filters.Select(filter => FilterJson.IsUntyped(filter)
            && _columns.FirstOrDefault(column => column.Key == filter.Column) is { } column
                ? FilterJson.Typed(filter, column.FilterType) : filter)];
        if (!typed.SequenceEqual(_filters))
        {
            _filters = typed;
        }
    }

    // Each selection the parent sets replaces the other, which the parent then hears was dropped.
    private async Task TakeSelectionFromParentAsync()
    {
        var droppedAllMatching = false;
        var droppedItems = false;
        if (SelectionMode == SelectionMode.Single && !EqualityComparer<TItem>.Default.Equals(SelectedItem,
                _selectedItemFromParent))
        {
            _selectedItemFromParent = SelectedItem;
            _selection.Clear();
            if (SelectedItem is { } item)
            {
                _selection[KeyOf(item)] = item;
            }
        }

        if (!ReferenceEquals(SelectedItems, _selectedFromParent))
        {
            _selectedFromParent = SelectedItems;
            // A selection the parent set itself ends the range; its echo of this grid's own report doesn't.
            if (!_selection.Keys.ToHashSet().SetEquals((SelectedItems ?? []).Select(KeyOf)))
            {
                _rangeAnchor = null;
            }

            _selection.Clear();
            foreach (var item in SelectedItems ?? [])
            {
                _selection[KeyOf(item)] = item;
            }

            // The AllMatching the parent still passes is the one these items replace.
            if (_selection.Count > 0 && _allMatching is not null)
            {
                TakeAllMatching(null);
                _allMatchingFromParent = AllMatching;
                droppedAllMatching = true;
            }
        }

        if (!ReferenceEquals(AllMatching, _allMatchingFromParent))
        {
            _allMatchingFromParent = AllMatching;
            // The parent's echo of this grid's own report changes nothing.
            if (SelectsAllMatching && !ReferenceEquals(AllMatching, _allMatching))
            {
                _rangeAnchor = null;
                droppedItems = AllMatching is not null && _selection.Count > 0;
                TakeAllMatching(AllMatching);
            }
        }

        if (droppedAllMatching)
        {
            await AllMatchingChanged.InvokeAsync(null);
        }

        if (droppedItems)
        {
            await SelectedItemsChanged.InvokeAsync([]);
            await SelectedItemChanged.InvokeAsync(default);
        }
    }

    private void TakeAllMatching(GridSelection? selection)
    {
        _allMatching = selection;
        _except.Clear();
        _except.UnionWith(selection?.Except ?? []);
        _allMatchingFor = null;
        if (selection is not null)
        {
            _selection.Clear();
        }
    }

    private bool IsSelected(TItem item) => _allMatching is null ? _selection.ContainsKey(KeyOf(item))
        : CanSelect(item) && !_except.Contains(KeyOf(item));

    private bool CanSelect(TItem item) => RowSelectable?.Invoke(item) != false;

    // The rows the header's box and Ctrl+A select, unless they select every matching row of a provider.
    private IEnumerable<TItem> RowsToSelect => (SelectAllPages ? _matchedItems : _rows).Where(CanSelect);

    private bool HasSelection => _selection.Count > 0 || _allMatching is not null;

    // A new filter, search or query, or other columns to search, clears every matching row, since its request no longer
    // describes the rows shown. Before the columns have joined, there is nothing to compare yet.
    private async Task ClearAllMatchingForNewFiltersAsync()
    {
        if (_allMatching is null || _shownColumns.Count == 0)
        {
            return;
        }

        _allMatchingFor ??= FiltersKey;
        if (_allMatchingFor != FiltersKey)
        {
            _rangeAnchor = null;
            TakeAllMatching(null);
            await AllMatchingChanged.InvokeAsync(null);
        }
    }

    private void TakeExpandedFromParent()
    {
        if (!ReferenceEquals(ExpandedItems, _expandedFromParent))
        {
            _expandedFromParent = ExpandedItems;
            _expanded.Clear();
            foreach (var item in ExpandedItems ?? [])
            {
                _expanded[KeyOf(item)] = item;
            }
        }
    }

    private bool IsExpanded(TItem item) => _expanded.ContainsKey(KeyOf(item));

    // A key's text can hold spaces, which an id can't, so it's escaped.
    private string DetailId(object key) => $"{DetailPrefix}-{Uri.EscapeDataString(_ids.IdOf(key))}";

    private string DeleteRefusedId => $"{DetailPrefix}-delete-refused";

    private async Task ToggleDetailAsync(TItem item, MouseEventArgs args)
    {
        var key = KeyOf(item);
        var open = !_expanded.Remove(key);
        if (open)
        {
            if (SingleDetail)
            {
                _expanded.Clear();
            }

            _expanded[key] = item;
        }

        Telemetry.Clicked(TelemetryName, args, open ? "open_detail" : "close_detail");
        await ExpandedItemsChanged.InvokeAsync([.. _expanded.Values]);
    }

    private async Task SetSelectionAsync(IEnumerable<TItem> items)
    {
        // The items may be a query over the selection, so they are read before it is cleared.
        List<TItem> chosen = [.. items];
        var before = _selection.Keys.ToHashSet();
        _selection.Clear();
        foreach (var item in chosen)
        {
            _selection[KeyOf(item)] = item;
        }

        // Only the user's clicks get here, and only a selection that changed counts.
        if (!before.SetEquals(_selection.Keys))
        {
            Telemetry.Used(TelemetryName, "select");
        }

        // A change to one row is heard on that row; a change to several says how many are selected now.
        var added = _selection.Keys.Count(key => !before.Contains(key));
        if (Math.Max(added, before.Count(key => !_selection.ContainsKey(key))) > 1)
        {
            Announcer.Polite(Format(Labels.SelectedCount, TbStrings.DataGridSelectedCount, _selection.Count));
        }

        IReadOnlyCollection<TItem> selected = [.. _selection.Values];
        await SelectedItemsChanged.InvokeAsync(selected);
        await SelectedItemChanged.InvokeAsync(selected.FirstOrDefault());
    }

    // Replaces the selected items with every row that matches the request, less the rows with these keys; a null
    // request selects nothing.
    private async Task SetAllMatchingAsync(GridRequest? request, IEnumerable<object> except)
    {
        // The keys may be a lazy query over _except, so they're copied before it's cleared.
        List<object> unselected = [.. except];
        var hadItems = _selection.Count > 0;
        var changed = (request is null) != (_allMatching is null) || hadItems || !_except.SetEquals(unselected);
        _selection.Clear();
        _except.Clear();
        _except.UnionWith(unselected);
        _allMatching = request is null ? null
            : new(request, [.. _except]) { Count = CountUnknown ? null : RowCount - _except.Count };
        _allMatchingFor = request is null ? null : FiltersKey;
        if (changed)
        {
            Telemetry.Used(TelemetryName, "select");
        }

        await AllMatchingChanged.InvokeAsync(_allMatching);
        if (hadItems)
        {
            await SelectedItemsChanged.InvokeAsync([]);
            await SelectedItemChanged.InvokeAsync(default);
        }
    }

    private GridRequest MatchingRequest => new(0, null, [.. _sorts])
    {
        Filters = [.. _filters], Search = SearchOrNull, SearchColumns = SearchedKeys, Query = _query,
    };

    private Task ToggleAsync(TItem item) => _allMatching is { } all
        ? SetAllMatchingAsync(all.Request, IsSelected(item) ? [.. _except, KeyOf(item)]
            : _except.Where(key => !Equals(key, KeyOf(item))))
        : SelectionMode == SelectionMode.Single ? SetSelectionAsync([item])
        : SetSelectionAsync(IsSelected(item) ? _selection.Values.Where(other => !Equals(KeyOf(other), KeyOf(item)))
            : [.. _selection.Values, item]);

    // The header box selects every row on the page, or with AllMatching or SelectAllPages every matching row, or
    // unselects them when all already are.
    private Task ToggleAllAsync() => AnsweredAsync(() =>
    {
        _rangeAnchor = null;
        return !AllSelected ? SelectAllAsync()
            : SelectsAllMatching ? SetAllMatchingAsync(null, [])
            : SetSelectionAsync(_selection.Values.ExceptBy(RowsToSelect.Select(KeyOf), KeyOf));
    });

    private async Task SelectAllAsync()
    {
        _rangeAnchor = null;
        if (!SelectsAllMatching)
        {
            await SetSelectionAsync([.. _selection.Values, .. RowsToSelect.Where(row => !IsSelected(row))]);
            return;
        }

        var already = _allMatching is not null && _except.Count == 0;
        await SetAllMatchingAsync(MatchingRequest, []);
        // Rows that aren't loaded are selected too, so the count is the provider's, which it may not know.
        if (!already)
        {
            Announcer.Polite(_allMatching?.Count is { } count
                ? Format(Labels.SelectedCount, TbStrings.DataGridSelectedCount, count)
                : Text(Labels.AllMatchingSelected, TbStrings.DataGridAllMatchingSelected));
        }
    }

    private void StartRange(object key)
    {
        _rangeAnchor = key;
        _rangeBase = [.. _selection.Values];
        _rangeBaseExcept = [.. _except];
    }

    // A row's handlers find its item by key as they run, since the parent can pass a new instance with the same key.
    private Task OnRowAsync(object key, Func<TItem, Task> handle) =>
        _rows.FindIndex(row => Equals(KeyOf(row), key)) is var at and >= 0 ? handle(_rows[at]) : Task.CompletedTask;

    // Focus goes to the row in the deleted one's place, or the one before it at the end: to its first cell in a grid,
    // or to its Delete button in a plain table, which has no cells to focus.
    private async Task DeleteRowAsync(TItem item, MouseEventArgs args)
    {
        var key = KeyOf(item);
        // A press while the row's delete is on its way, such as the second click of a double-click, asks only once.
        if (!_deleting.Add(key))
        {
            return;
        }

        try
        {
            var at = _rows.FindIndex(row => Equals(KeyOf(row), key));
            var label = LabelOf(item);
            var delete = new GridRowDelete<TItem>(item);
            await OnRowDelete.InvokeAsync(delete);
            if (delete.Error is { } refused)
            {
                _deleteRefused = (key, refused);
                _rowVersion++;
                Announcer.Assertive(refused);
                return;
            }

            var hadParent = _parentOf.TryGetValue(key, out var parent);
            await RefreshAsync();
            if (hadParent)
            {
                await ReloadParentAsync(parent!);
            }

            // A handler that kept the row without an error, such as when the user said no to its confirmation, deleted
            // nothing.
            if (_rows.Exists(row => Equals(KeyOf(row), key)))
            {
                return;
            }

            // An edit of the row would otherwise be saved later for an item that's gone.
            if (_edit is { } open && Equals(open.Key, key))
            {
                EndEdit();
            }

            Telemetry.Clicked(TelemetryName, args, "delete");
            Announcer.Polite(Format(Labels.RowDeleted, TbStrings.DataGridRowDeleted, label));
            await NextRenderAsync();
            if (_handle is null)
            {
                return;
            }

            if (_rows.Count == 0)
            {
                await _handle.InvokeVoidAsync("focusDelete", (string?)null);
            }
            else if (_rows[Math.Min(at, _rows.Count - 1)] is var next && IsGrid)
            {
                await _handle.InvokeVoidAsync("focusCell", IdOf(next), _shownColumns.FirstOrDefault()?.Key);
            }
            else
            {
                // A row that can't be deleted has no button to focus, so the nearest that has one takes it, the one
                // below when two are as near.
                var nearest = Enumerable.Range(0, _rows.Count).Where(place => CanDeleteRow(_rows[place]))
                    .OrderBy(place => place < at ? at - place : place - at + 1).ThenByDescending(place => place);
                await _handle.InvokeVoidAsync("focusDelete",
                    nearest.Select(place => IdOf(_rows[place])).FirstOrDefault());
            }
        }
        finally
        {
            _deleting.Remove(key);
        }
    }

    private async Task ChooseAsync(TItem item)
    {
        if (!CanSelect(item))
        {
            return;
        }

        await ToggleAsync(item);
        StartRange(KeyOf(item));
    }

    // Selects from the anchor to this row, on top of what the range started with. With no anchor among the rows, as
    // when none was chosen or it has been filtered away, the range starts at this row, which it adds and never toggles.
    private Task ExtendRangeAsync(TItem item)
    {
        var to = _rows.FindIndex(row => Equals(KeyOf(row), KeyOf(item)));
        // The rows can change while a row's event is on its way here, so the row may be gone.
        if (to < 0)
        {
            return Task.CompletedTask;
        }

        var from = _rows.FindIndex(row => Equals(KeyOf(row), _rangeAnchor));
        if (from < 0)
        {
            StartRange(KeyOf(item));
            from = to;
        }

        var range = _rows.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1).Where(CanSelect);
        return _allMatching is { } all ? SetAllMatchingAsync(all.Request, _rangeBaseExcept.Except(range.Select(KeyOf)))
            : SetSelectionAsync([.. _rangeBase, .. range]);
    }

    // With no chosen row among the rows, the row that Shift and an arrow moved from anchors the range.
    private Task OnRowExtendedAsync(TItem item, RowExtendEventArgs args)
    {
        if (!_rows.Exists(row => Equals(KeyOf(row), _rangeAnchor))
            && _rows.FindIndex(row => IdOf(row) == args.From) is >= 0 and var start)
        {
            StartRange(KeyOf(_rows[start]));
        }

        return ExtendRangeAsync(item);
    }

    private bool AllSelected => SelectsAllMatching ? _allMatching is not null && _except.Count == 0
        : _selection.Count > 0 && RowsToSelect.Any() && RowsToSelect.All(IsSelected);

    private bool SomeSelected => !AllSelected
        && (_allMatching is not null || _selection.Count > 0 && RowsToSelect.Any(IsSelected));

    // Nothing for the header's box to select. A provider's grid may have rows it can select that aren't loaded.
    private bool NoneToSelect => SelectsAllMatching ? _rows.Count == 0 : !RowsToSelect.Any();

    private bool FollowsFocus => SelectionFollowsFocus && SelectionMode == SelectionMode.Single;

    private async Task OnRowClickedAsync(TItem item, RowClickEventArgs args)
    {
        if (OnRowClick.HasDelegate)
        {
            Telemetry.Used(TelemetryName, "activate", args.Input == "keyboard" ? "keyboard" : "pointer");
            await OnRowClick.InvokeAsync(item);
        }

        if (RowClickSelects && SelectionMode != SelectionMode.None)
        {
            await (args.ShiftKey && SelectionMode == SelectionMode.Multiple ? ExtendRangeAsync(item) : ChooseAsync(item));
        }
    }

    private object KeyOf(TItem item) => KeySelector?.Invoke(item) ?? item!;

    // The selection, open rows, a batch's changes and its undo steps hold the item they had, so swap in the reloaded
    // item with the same key. A change on its way to the save handler keeps its item: once the handler returns, the
    // save matches it by reference.
    private void TakeReloadedItems(List<TItem> rows)
    {
        // Only rows the grid holds on to are looked up: the selection, open rows, edits and so on.
        HashSet<object> held = [.. _rangeBase.Select(KeyOf), .. _selection.Keys, .. _changes.Keys.Select(key => key.Key),
            .. _deleted.Keys, .. _history.Keys, .. _expanded.Keys, .. _openParents.Keys];
        if (held.Count == 0)
        {
            return;
        }

        // Without a data provider every item is known, including those on other pages, filtered out or under a closed
        // parent. Outside a tree their keys haven't been checked for clashes.
        var loaded = new Dictionary<object, TItem>();
        foreach (var item in IsTree ? _treeItems.Values : DataProvider is null ? Items ?? [] : [])
        {
            if (KeyOf(item) is var key && held.Contains(key))
            {
                loaded.TryAdd(key, item);
            }
        }

        foreach (var row in rows)
        {
            loaded[KeyOf(row)] = row;
        }

        _rangeBase = [.. _rangeBase.Select(item => loaded.GetValueOrDefault(KeyOf(item), item))];
        foreach (var (key, change) in _changes.ToList())
        {
            if (loaded.TryGetValue(key.Key, out var row) && !ReferenceEquals(row, change.Item)
                && !_sending.Contains(key))
            {
                _changes[key] = change with { Item = row };
            }
        }

        foreach (var kept in (IEnumerable<IDictionary<object, TItem>>)[_selection, _deleted, _expanded, _openParents])
        {
            foreach (var key in kept.Keys.Where(loaded.ContainsKey).ToList())
            {
                kept[key] = loaded[key];
            }
        }

        _history.TakeReloaded(loaded);
    }

    private string IdOf(TItem item) => _ids.IdOf(KeyOf(item));

    private string LabelOf(TItem item) => RowLabel?.Invoke(item)
        ?? _columns.Select(column => column.TextOf(item)).FirstOrDefault(text => text is not null) ?? IdOf(item);

    internal string RowActionsName(TItem item) =>
        Format(Labels.RowActions, TbStrings.DataGridRowActions, LabelOf(item));

    internal string MoreRowActionsName(TItem item) =>
        Format(Labels.MoreRowActions, TbStrings.DataGridMoreRowActions, LabelOf(item));

    internal string RowActionName(string action, TItem item) =>
        Format(Labels.RowAction, TbStrings.DataGridRowAction, action, LabelOf(item));

    private string Text(string? label, string key) => label ?? Localizer[key];

    internal string YesNo(bool value) =>
        value ? Text(Labels.FilterYes, TbStrings.DataGridFilterYes) : Text(Labels.FilterNo, TbStrings.DataGridFilterNo);

    private string Format(string? label, string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Text(label, key), args);

    // The rows the page shows, as the pager's summary words them.
    private string PageRangeText(int size)
    {
        var (first, last) = TbPagination.ItemsOn(Math.Min(_page, PageCount), size, _total);
        return RangeText(first, last);
    }

    private string RangeText(int first, int last) => CountUnknown
        ? Format(Labels.RangeOfMany, TbStrings.DataGridRangeOfMany, first, last)
        : Format(Labels.Range, TbStrings.DataGridRange, first, last, _total);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        MoveGroups.Leave(_joinedGroup, this);
        _keepsPrerendered?.Dispose();
        _load?.Cancel();
        _exporting.Cancel();
        foreach (var loading in _childLoads.Values)
        {
            loading.Cancel.Cancel();
        }

        ForgetGroupContents();

        _scrollAfterRender?.Done.TrySetResult();
        _attached.TrySetResult();
        _nextRender?.TrySetResult();
        _drawing.ForEach(drawn => drawn.TrySetResult());
        EndEdit();
        _changeChecks.Cancel();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        if (_reorder is not null)
        {
            await _reorder.DisposeHandleAsync();
        }

        _moveEvents?.Dispose();
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A board of columns whose cards move within a column and between columns, by dragging a card's handle or
/// with the keys on it: Up and Down within the column, Left and Right to the column before or after. The board
/// doesn't move cards itself: <see cref="OnMove"/> asks the app to, and <see cref="CanMove"/> or, with
/// <see cref="LimitMode"/> set to <see cref="KanbanLimitMode.Refuse"/>, a column's limits can refuse.</summary>
/// <typeparam name="TItem">The type of the cards.</typeparam>
public partial class TbKanban<TItem> : ISortableBoard
{
    private string Id => field ??= $"tb-kanban-{ElementIds.For(Services).Next()}";
    // Without a MoveGroup, the columns' lists share this group, so cards move only between this board's columns.
    private string OwnGroup => field ??= $"tb-kanban-{ElementIds.For(Services).Next()}";
    // The group this board last owned lists in, so a new MoveGroup leaves the old one.
    private string? _owned;
    private ElementReference _board;
    private IJSObjectReference? _script;
    private bool _disposed;
    private static readonly Icon CollapseIcon = BuiltInIcons.ChevronStart with { MirrorsInRightToLeft = true };
    private static readonly Icon ExpandIcon = BuiltInIcons.ChevronEnd with { MirrorsInRightToLeft = true };

    private HashSet<string> _collapsed = [];
    // The collapsed columns last given, so a parent's render that passes the same collection leaves the user's
    // toggles alone.
    private IReadOnlyCollection<string>? _givenCollapsed;
    private List<TItem> _selected = [];
    private HashSet<object> _selectedKeys = [];
    // As with the collapsed columns, a parent's render that passes the same selection keeps the user's choices.
    private IReadOnlyCollection<TItem>? _givenSelected;
    // Counts the opens and selections the app has answered, so a test can wait for its own.
    private int _handled;

    /// <summary>Names the board for screen readers, such as "Trail work". Required.</summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = "";

    /// <summary>The columns, left to right, each with its cards. Apply each <see cref="OnMove"/> to them. With
    /// <see cref="Lanes"/>, they give only their headings and limits, and the lanes hold the cards.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<KanbanColumn<TItem>> Columns { get; set; } = [];

    /// <summary>Swimlanes: rows across the columns, such as a team or a priority, each with its cards in each column.
    /// With them, each column's cards come from the lanes rather than its own <see cref="KanbanColumn{TItem}.Cards"/>,
    /// each lane's cell of a column is a list of its own, and a move's lists are the cells'
    /// <see cref="KanbanLane{TItem}.CellId"/>s. A card's Left and Right stay in its lane. An empty list shows no lanes.
    /// </summary>
    [Parameter]
    public IReadOnlyList<KanbanLane<TItem>>? Lanes { get; set; }

    /// <summary>Draws a card. Required.</summary>
    [Parameter, EditorRequired]
    public RenderFragment<TItem> CardTemplate { get; set; } = default!;

    /// <summary>A card's name, which its move handle and the announcements use, such as a task's title. Without it, the
    /// card's <see cref="object.ToString"/> is used.</summary>
    [Parameter]
    public Func<TItem, string>? CardLabel { get; set; }

    /// <summary>A card's identity, so a card keeps its place in the page as cards move. Without it, the card itself is
    /// the key. For cards that have no id and can equal one another, use <see cref="ReferenceKey.Of"/>.</summary>
    [Parameter]
    public Func<TItem, object>? KeySelector { get; set; }

    /// <summary>Raised when the user moves a card. Within a column, apply it with
    /// <see cref="SortableMove{TItem}.ApplyTo"/>; between columns, its <see cref="SortableMove{TItem}.FromList"/> and
    /// <see cref="SortableMove{TItem}.ToList"/> are the columns' <see cref="KanbanColumn{TItem}.Id"/>s, and
    /// <see cref="SortableMove{TItem}.ApplyBetween"/> applies it. With <see cref="Lanes"/>, they are the cells'
    /// <see cref="KanbanLane{TItem}.CellId"/>s, and <see cref="SortableMove{TItem}.ApplyBetween"/> applies any move,
    /// such as to another lane of the same column. With a <see cref="MoveGroup"/>, they start with the board's
    /// <see cref="MoveListId"/>, and a card that comes from another list of the group is raised here too, while one
    /// that leaves the board is raised on the list it goes to.</summary>
    [Parameter]
    public EventCallback<SortableMove<TItem>> OnMove { get; set; }

    /// <summary>Asked after the board's own check of the limits when <see cref="LimitMode"/> is
    /// <see cref="KanbanLimitMode.Refuse"/>: while a card is dragged over a place, before a move is made, and as a
    /// card's handle menu opens. The menu turns off a refused move within the column, without saying why. A refusal's
    /// reason shows beside the drop and is read out when a move is tried. With a <see cref="MoveGroup"/>, a card that
    /// comes from another list of the group is checked here too, while one that leaves the board is checked by the
    /// list it goes to.</summary>
    [Parameter]
    public Func<SortableMove<TItem>, Task<MoveCheck>>? CanMove { get; set; }

    /// <summary>Which cards the user can move; without it, all of them. One that can't move, such as a locked or
    /// approved one, has no handle, so no drag, key or menu moves it, on the board or off it, and its content lines up
    /// with the others'. The others can still move past it. Tab reaches such a card only with
    /// <see cref="OnCardActivate"/> or a checkbox. It runs as each card renders, so keep it fast.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemMovable { get; set; }

    /// <summary>A name shared with the <see cref="TbSortable{TItem}"/> lists, data grids and other boards that cards
    /// move between, such as a backlog beside the board.
    /// Each open column, or with <see cref="Lanes"/> each cell, is then a list of the group, named in the other lists'
    /// menus by its title, or a cell by its column and lane. A card moves to another list by a drag or from its
    /// handle's menu, and without lanes by Left in the first column or Right in the last to the list of the group
    /// beside the board; an item from another list moves into a column the same ways. A move is checked with the
    /// <c>CanMove</c> and raised on the <c>OnMove</c> of the list it goes to, not the one it leaves, so one handler can
    /// apply every move with <see cref="SortableMove{TItem}.ApplyBetween"/>. The board's limits still hold: a card that
    /// comes in counts toward its column's <see cref="KanbanColumn{TItem}.Limit"/>, and one that leaves counts against
    /// its <see cref="KanbanColumn{TItem}.MinLimit"/>. The lists must have the same item type. Needs a
    /// <see cref="MoveListId"/>. A <see cref="TbTreeView{TItem, TKey}"/> with that <c>MoveGroup</c> is a list of the
    /// group too, which checks and raises a card moved into it as a <see cref="TreeMove{TItem}"/>.</summary>
    [Parameter]
    public string? MoveGroup { get; set; }

    /// <summary>Names the board in a move's <see cref="SortableMove{TItem}.FromList"/> and
    /// <see cref="SortableMove{TItem}.ToList"/> with a <see cref="MoveGroup"/>, such as <c>"board"</c>: each column's
    /// list is then <c>{MoveListId}/{columnId}</c>, such as <c>"board/doing"</c>, or with <see cref="Lanes"/> each
    /// cell's is <c>{MoveListId}/{CellId}</c>, in moves between the board's own columns too. Required with a
    /// <see cref="MoveGroup"/>, and the lists it names must be unique within it.</summary>
    [Parameter]
    public string? MoveListId { get; set; }

    /// <summary>Drawn at the foot of each column, such as a button that adds a card to it.</summary>
    [Parameter]
    public RenderFragment<KanbanColumn<TItem>>? ColumnFooterTemplate { get; set; }

    /// <summary>Shows a button in each column's header that collapses the column to its title and count, and opens it
    /// again. A collapsed column shows no cards and no <see cref="ColumnFooterTemplate"/>, and no card can move into it
    /// until it's open.</summary>
    [Parameter]
    public bool Collapsible { get; set; }

    /// <summary>What the board does with a move that would take a column, or a lane's cell with its own
    /// <see cref="KanbanLane{TItem}.Limits"/>, over its <see cref="KanbanColumn{TItem}.Limit"/> or under its
    /// <see cref="KanbanColumn{TItem}.MinLimit"/>. With <see cref="KanbanLimitMode.Warn"/>, the default, the card moves
    /// and the move reads out which limit it broke; with <see cref="KanbanLimitMode.Refuse"/>, it stays and the reason
    /// is read out. Moves by drag, key and menu are treated alike.</summary>
    [Parameter]
    public KanbanLimitMode LimitMode { get; set; }

    /// <summary>Raised with the card when the user opens it: a click on its body, or Enter while its body has focus,
    /// such as to show the card's details. Its body is then a button that takes focus, and Space on it opens the card
    /// too on a board without <see cref="SelectedCardsChanged"/>. The card's handle keeps its own keys and menu.
    /// </summary>
    [Parameter]
    public EventCallback<TItem> OnCardActivate { get; set; }

    /// <summary>The selected cards. Bind it with <c>@bind-SelectedCards</c> to let people select cards: each card then
    /// has a checkbox, named "Select" and the card's <see cref="CardLabel"/>, that selects it or deselects it. With
    /// <see cref="OnCardActivate"/>, Space on a card's body, or a click on it with Ctrl, or Cmd on a Mac, does too, and
    /// a plain click opens the card. Without <see cref="SelectedCardsChanged"/>, cards can't be selected. Cards are
    /// told apart by <see cref="KeySelector"/>.</summary>
    [Parameter]
    public IReadOnlyCollection<TItem>? SelectedCards { get; set; }

    /// <summary>Raised with the selected cards, in the order they were selected, each time the user selects or
    /// deselects one.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TItem>> SelectedCardsChanged { get; set; }

    /// <summary>The <see cref="KanbanColumn{TItem}.Id"/>s of the collapsed columns. Bind it with
    /// <c>@bind-CollapsedColumns</c> to keep them, such as in the user's settings, or pass the same collection on each
    /// render. Set <see cref="Collapsible"/> too, so people can open them.</summary>
    [Parameter]
    public IReadOnlyCollection<string>? CollapsedColumns { get; set; }

    /// <summary>Raised with the collapsed columns' ids each time a column collapses or opens.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<string>> CollapsedColumnsChanged { get; set; }

    /// <summary>Draws only the cards near the view in each column, or with <see cref="Lanes"/> in each cell, so a
    /// column of thousands of cards stays quick. Every card is then <see cref="CardSize"/> tall, and content past that
    /// is cut off. Screen readers still hear each card's place among all of its column's cards, and a card moved by a
    /// key or its menu to a place that isn't drawn is drawn and scrolled into view with its handle focused. Before the
    /// page is interactive, including while it prerenders, every card is drawn.</summary>
    [Parameter]
    public bool Virtualize { get; set; }

    /// <summary>The height of every card, in pixels, when <see cref="Virtualize"/> is on, its padding and border
    /// included. Defaults to 64, which fits a line of text and a line of caption below it at the default font size.
    /// Being in pixels, it doesn't grow with the user's font size or text spacing, so leave room.</summary>
    [Parameter]
    public float CardSize { get; set; } = 64;

    /// <summary>Turns off the cards' move handles, so no card can move.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words it shows and reads out, in place of the app's text for the <see cref="TbStrings"/> keys.
    /// </summary>
    [Parameter]
    public KanbanLabels Labels { get; set; } = new();

    /// <summary>A label this board's use is counted under, such as <c>"trail-work"</c>, so the app can see how people
    /// use it through the <c>Trailblazor</c> meter: counted in <c>trailblazor.control.shown</c> when it first renders,
    /// and in <c>trailblazor.control.used</c> with an action: <c>move</c>, with the input <c>pointer</c> or
    /// <c>keyboard</c>, each time a card moves, <c>refuse</c> each time a move is refused, <c>activate</c> each time a
    /// card is opened, <c>select</c> each time one is selected or deselected, and <c>collapse</c> or <c>expand</c> each
    /// time a column collapses or opens. With a <see cref="MoveGroup"/>, a card that leaves the board counts
    /// <c>move</c> or <c>refuse</c> here, and one that comes in counts on the list it left. Which card or column is
    /// never recorded.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private SortableGroups Groups { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    /// <summary>Finds the card a <see cref="TbContextMenu"/> around the board opened on: each card carries its key as
    /// <c>data-context-key</c>, so pass the menu's <see cref="ContextMenuContext.Key"/>. Returns false when the menu
    /// opened outside the cards, or on one that's gone. Give each card a different <see cref="KeySelector"/> key, since
    /// of two in different columns that share one, it finds the first. Keys are unique only within one board, so a list,
    /// grid or tree inside a card needs a context menu of its own.</summary>
    public bool TryGetItem(string? contextKey, [MaybeNullWhen(false)] out TItem item)
    {
        foreach (var list in Groups.Lists<TbSortable<TItem>>(Group))
        {
            if (Groups.BoardOf(Group, list.MoveListId) == this && list.TryGetItem(contextKey, out item))
            {
                return true;
            }
        }

        item = default;
        return false;
    }

    private bool IsFull(KanbanColumn<TItem> column) => CountOf(column) >= column.Limit;

    private bool IsUnder(KanbanColumn<TItem> column) => CountOf(column) < column.MinLimit;

    private string UnderText(int? minimum) => string.Format(CultureInfo.CurrentCulture,
        Labels.Under ?? Localizer[TbStrings.KanbanUnder], minimum);

    private int CountOf(KanbanColumn<TItem> column) =>
        ShownLanes?.Sum(lane => CardsIn(lane, column).Count) ?? column.Cards.Count;

    private static IReadOnlyList<TItem> CardsIn(KanbanLane<TItem> lane, KanbanColumn<TItem> column) =>
        lane.Cards.GetValueOrDefault(column.Id) ?? [];

    private static string CellLabel(KanbanColumn<TItem> column, KanbanLane<TItem> lane) =>
        $"{column.Title.Trim()}, {lane.Title.Trim()}";

    // An empty list of lanes shows the columns as a board without lanes does.
    private IReadOnlyList<KanbanLane<TItem>>? ShownLanes => Lanes is { Count: > 0 } ? Lanes : null;

    // The lanes' count sets the grid's rows: the headers, one per lane, then the footers.
    private string? BoardStyle => Styles.Join(ShownLanes is { } lanes
        ? $"--_tb-kanban-lanes: {lanes.Count.ToString(CultureInfo.InvariantCulture)}" : null, Style);

    private string ColumnCount(KanbanColumn<TItem> column) => CountText(CountOf(column), column.Limit);

    private string CountText(int count, int? limit) => limit is not null
        ? string.Format(CultureInfo.CurrentCulture, Labels.Count ?? Localizer[TbStrings.KanbanCount], count, limit)
        : count.ToString(CultureInfo.CurrentCulture);

    // A lane's limits for its cell of a column, which apply there as well as the column's own.
    private static KanbanLimit? LimitIn(KanbanLane<TItem> lane, KanbanColumn<TItem> column) =>
        lane.Limits?.GetValueOrDefault(column.Id);

    // With OnCardActivate, each card's body is a button.
    private bool HasBody => OnCardActivate.HasDelegate;

    private bool Selectable => SelectedCardsChanged.HasDelegate;

    private bool IsSelected(TItem card) => _selectedKeys.Contains(KeyOf(card));

    private object KeyOf(TItem card) => KeySelector?.Invoke(card) ?? card!;

    private string SelectLabel(TItem card) => string.Format(CultureInfo.CurrentCulture,
        Labels.Select ?? Localizer[TbStrings.KanbanSelect], CardLabel?.Invoke(card) ?? card?.ToString());

    private int? Handled => RendererInfo.IsInteractive ? _handled : null;

    private string Group => MoveGroup ?? OwnGroup;

    // In a MoveGroup, the board's lists are named after it, so they stay apart from the group's other lists.
    private string ListIdOf(string columnOrCell) => MoveGroup is null ? columnOrCell : $"{MoveListId}/{columnOrCell}";

    private string ListIdOf(KanbanLane<TItem> lane, KanbanColumn<TItem> column) => ListIdOf(lane.CellId(column.Id));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(AriaLabel))
        {
            throw new InvalidOperationException($"{nameof(TbKanban<TItem>)} needs an {nameof(AriaLabel)}.");
        }

        if (MoveGroup is not null && string.IsNullOrEmpty(MoveListId))
        {
            throw new InvalidOperationException($"A {nameof(TbKanban<TItem>)} with a {nameof(MoveGroup)} needs a "
                + $"{nameof(MoveListId)}, which names its columns in moves between the group's lists.");
        }

        // A cell's id joins its lane's and column's with a slash, so an id with one could name two cells.
        if (ShownLanes is { } lanes && lanes.Select(lane => lane.Id).Concat(Columns.Select(column => column.Id))
            .FirstOrDefault(id => id.Contains('/')) is { } slashed)
        {
            throw new InvalidOperationException(
                $"{nameof(TbKanban<TItem>)} with {nameof(Lanes)} can't take the id \"{slashed}\": lane and column ids "
                + "can't hold a slash.");
        }

        if (!ReferenceEquals(CollapsedColumns, _givenCollapsed))
        {
            _givenCollapsed = CollapsedColumns;
            _collapsed = [.. CollapsedColumns ?? []];
        }

        if (!ReferenceEquals(SelectedCards, _givenSelected))
        {
            _givenSelected = SelectedCards;
            _selected = [.. SelectedCards ?? []];
            _selectedKeys = [.. _selected.Select(KeyOf)];
        }

        ThrowIfListIdTaken();
        OrderColumns();
    }

    // The cards' menus offer the columns in the board's order, even one that opens after the others rendered, and the
    // columns of a virtualized board, even one that opens, size their cards for it. The board also counts the moves
    // made from its columns and the ones refused.
    private void OrderColumns()
    {
        if (_owned != Group)
        {
            Groups.Disown(_owned, this);
            _owned = Group;
        }

        Groups.Own(Group, this, ShownLanes is not { } lanes ? [.. Columns.Select(column => ListIdOf(column.Id))]
            : [.. lanes.SelectMany(lane => Columns.Select(column => ListIdOf(lane, column)))]);
    }

    // A column's list id joins MoveListId and the column's id, so a clash names those rather than the joined id.
    private void ThrowIfListIdTaken()
    {
        if (MoveGroup is null)
        {
            return;
        }

        HashSet<string?> taken = [.. Groups.Lists<ISortableGroupMember>(MoveGroup)
            .Where(list => Groups.BoardOf(MoveGroup, list.ListId) != this).Select(list => list.ListId),
            .. Groups.OwnedByOthers(MoveGroup, this)];
        foreach (var column in Columns)
        {
            var ids = ShownLanes is { } lanes ? lanes.Select(lane => ListIdOf(lane, column)) : [ListIdOf(column.Id)];
            if (ids.FirstOrDefault(taken.Contains) is { } id)
            {
                throw new InvalidOperationException($"The {nameof(TbKanban<TItem>)} column \"{column.Id}\" would join "
                    + $"the group \"{MoveGroup}\" as \"{id}\", from its {nameof(MoveListId)} and its id, but another "
                    + $"list of the group has that id; give the board another {nameof(MoveListId)}.");
            }
        }
    }

    float? ISortableBoard.ItemSize => Virtualize ? CardSize : null;

    KeyIds ISortableBoard.Ids { get; } = new();

    void ISortableBoard.Used(string action, string? input) => Telemetry.Used(TelemetryName, action, input);

    string? ISortableBoard.Keeps(string fromList, string? toList) =>
        LimitMode == KanbanLimitMode.Refuse ? Broken(fromList, toList, refusing: true).FirstOrDefault() : null;

    IReadOnlyList<string> ISortableBoard.Breaks(string fromList, string? toList) =>
        [.. Broken(fromList, toList, refusing: false)];

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        Telemetry.Rendered(TelemetryName);
        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/kanban.js");
            if (_disposed)
            {
                return;
            }

            var script = await module.InvokeAsync<IJSObjectReference?>("attachKanban", _board);
            if (script is not null && _disposed)
            {
                await script.DisposeHandleAsync();
                return;
            }

            _script = script;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the board went with it.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        Groups.Disown(_owned, this);
        if (_script is not null)
        {
            await _script.DisposeHandleAsync();
        }
    }

    private async Task<MoveCheck> CheckAsync(SortableMove<TItem> move)
    {
        if (LimitMode == KanbanLimitMode.Refuse
            && Broken(move.FromList, move.ToList, refusing: true).FirstOrDefault() is { } reason)
        {
            return MoveCheck.Refuse(reason);
        }

        return CanMove is null ? MoveCheck.Allow : await CanMove(move);
    }

    // The limits a move breaks, worded as why it's refused or as what it did: the list it joins already holds its most
    // cards, or the one it leaves its fewest. A move within what a limit counts, such as between a column's lanes for
    // the column's own limits, changes no count.
    private IEnumerable<string> Broken(string? fromList, string? toList, bool refusing)
    {
        foreach (var to in Limits(toList))
        {
            if (to.Max is { } most && to.Count >= most && !Holds(to, fromList))
            {
                yield return refusing ? Said(Labels.Full, TbStrings.KanbanFull, to.Title, most)
                    : Said(Labels.OverLimit, TbStrings.KanbanOverLimit, to.Title, most);
            }
        }

        foreach (var from in Limits(fromList))
        {
            if (from.Min is { } least && from.Count <= least && !Holds(from, toList))
            {
                yield return refusing ? Said(Labels.AtMinimum, TbStrings.KanbanAtMinimum, from.Title, least)
                    : Said(Labels.UnderMinimum, TbStrings.KanbanUnderMinimum, from.Title, least);
            }
        }
    }

    // The limits on a list: its lane's own for its cell, when the lane has some for the column, then the column's.
    private IEnumerable<Limited> Limits(string? list)
    {
        if (Columns.FirstOrDefault(column => column.Id == ColumnOf(list)) is not { } column)
        {
            yield break;
        }

        if (ShownLanes?.FirstOrDefault(lane => ListIdOf(lane, column) == list) is { } lane
            && LimitIn(lane, column) is { } limit)
        {
            yield return new(CellLabel(column, lane), CardsIn(lane, column).Count, limit.Max, limit.Min, column.Id,
                list);
        }

        yield return new(column.Title, CountOf(column), column.Limit, column.MinLimit, column.Id, null);
    }

    private bool Holds(Limited limited, string? list) =>
        limited.Cell is null ? ColumnOf(list) == limited.Column : list == limited.Cell;

    // The id of the column that owns this list, directly or through one of its lanes' cells; null for a list outside
    // the board.
    private string? ColumnOf(string? list) => Columns.FirstOrDefault(column => ShownLanes is not { } lanes
        ? ListIdOf(column.Id) == list : lanes.Any(lane => ListIdOf(lane, column) == list))?.Id;

    private string ToggleLabel(KanbanColumn<TItem> column) => string.Format(CultureInfo.CurrentCulture,
        Labels.Cards ?? Localizer[TbStrings.KanbanCards], column.Title);

    private async Task ToggleAsync(KanbanColumn<TItem> column, MouseEventArgs args)
    {
        var collapsing = _collapsed.Add(column.Id);
        if (!collapsing)
        {
            _collapsed.Remove(column.Id);
        }

        Telemetry.Clicked(TelemetryName, args, collapsing ? "collapse" : "expand");
        OrderColumns();
        await CollapsedColumnsChanged.InvokeAsync([.. _collapsed]);
    }

    // The limits a move breaks are worked out from the counts before the app applies it, and read out just before the
    // sortable says where the card went, so they come first.
    private async Task MoveAsync(SortableMove<TItem> move)
    {
        List<string> broken = [.. Broken(move.FromList, move.ToList, refusing: false)];
        await OnMove.InvokeAsync(move);
        foreach (var message in broken)
        {
            Announcer.Polite(message);
        }
    }

    private string Said(string? label, string key, string title, int limit) =>
        string.Format(CultureInfo.CurrentCulture, label ?? Localizer[key], title, limit);

    // A plain click on a card's body opens the card, and with a selection a click with Ctrl or Cmd selects it.
    private Task ClickAsync(TItem card, MouseEventArgs args) => HandleAsync(() =>
        Selectable && (args.CtrlKey || args.MetaKey)
            ? ToggleSelectedAsync(card, ControlTelemetry.InputOf(args), announce: true)
            : ActivateAsync(card, ControlTelemetry.InputOf(args)));

    // The handle and the checkbox beside the body hear their own keys, so these never reach them.
    private Task KeyAsync(TItem card, KeyboardEventArgs args)
    {
        if (args.Repeat || args.AltKey || args.CtrlKey || args.MetaKey || args.ShiftKey)
        {
            return Task.CompletedTask;
        }

        return args.Key switch
        {
            "Enter" => HandleAsync(() => ActivateAsync(card, "keyboard")),
            " " => HandleAsync(() => Selectable ? ToggleSelectedAsync(card, "keyboard", announce: true)
                : ActivateAsync(card, "keyboard")),
            _ => Task.CompletedTask,
        };
    }

    private Task SelectAsync(TItem card) => HandleAsync(() => ToggleSelectedAsync(card, input: null, announce: false));

    private async Task HandleAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        finally
        {
            _handled++;
            StateHasChanged();
        }
    }

    private Task ActivateAsync(TItem card, string input)
    {
        if (!OnCardActivate.HasDelegate)
        {
            return Task.CompletedTask;
        }

        Telemetry.Used(TelemetryName, "activate", input);
        return OnCardActivate.InvokeAsync(card);
    }

    // The checkbox reads out its own change, but a shortcut on the body changes the checkbox beside it, so that is
    // announced.
    private async Task ToggleSelectedAsync(TItem card, string? input, bool announce)
    {
        var key = KeyOf(card);
        var deselected = _selectedKeys.Remove(key);
        if (deselected)
        {
            _selected.RemoveAll(selected => Equals(KeyOf(selected), key));
        }
        else
        {
            _selectedKeys.Add(key);
            _selected.Add(card);
        }

        Telemetry.Used(TelemetryName, "select", input);
        await SelectedCardsChanged.InvokeAsync([.. _selected]);
        if (announce)
        {
            Announcer.Polite(string.Format(CultureInfo.CurrentCulture, deselected
                ? Labels.Deselected ?? Localizer[TbStrings.KanbanDeselected]
                : Labels.Selected ?? Localizer[TbStrings.KanbanSelected], CardLabel?.Invoke(card) ?? card?.ToString()));
        }
    }

    // The cards a limit counts, with the title a move that breaks it reads out: a column, or a lane's cell with limits
    // of its own.
    private sealed record Limited(string Title, int Count, int? Max, int? Min, string Column, string? Cell);
}

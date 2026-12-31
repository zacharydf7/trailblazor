using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A list whose items the user puts in order, by dragging an item's handle or with the arrow keys on it.
/// The list doesn't move items itself: <see cref="OnMove"/> asks the app to, and <see cref="CanMove"/> can
/// refuse.</summary>
/// <typeparam name="TItem">The type of the items.</typeparam>
public sealed partial class TbSortable<TItem> : TbComponentBase, IFlatMoveList<TItem>
{
    private readonly KeyIds _ids = new();
    private ElementReference _list;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<SortableEvents>? _events;
    private ItemMover<TItem>? _mover;
    private readonly MoveMenuChecks _menuChecks = new();
    private ControlTelemetry? _telemetry;
    private bool _disposed;
    // Counts the moves the user asked for that the app has answered, made or refused, so a test can wait for its own.
    private int _answered;
    // Whether CanMove refused the last move, which counts for a move the user asked for, not one from MoveAsync.
    private bool _refused;
    // With an item size from the group, the items the browser last asked to draw, those in view and a few either side;
    // until it asks, the first ones.
    private readonly ShownWindow _window = new();
    // The key of the item last focused, dragged or moved by a key or its menu, which stays drawn so focus has somewhere
    // to stay.
    private object? _held;
    private bool _focusHeld;

    /// <summary>The items, in the order they show. Apply each <see cref="OnMove"/> to them.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>What each item shows beside its handle.</summary>
    [Parameter, EditorRequired]
    public RenderFragment<TItem> ItemTemplate { get; set; } = default!;

    /// <summary>What the list shows while it has no items, such as "No trails yet".</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>The list's accessible name, such as "Rules".</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>The item's name for its handle's label, which is also said after it moves. Defaults to
    /// <see cref="object.ToString"/>. When it's set, the test helpers find the item by it; otherwise they use the
    /// item's text.</summary>
    [Parameter]
    public Func<TItem, string>? ItemLabel { get; set; }

    /// <summary>What tells the items apart as they move, such as an id. Defaults to the item itself, which suits
    /// strings and other values that stay unique. Items that can equal one another, or whose equality changes as
    /// they're edited (instances of a class that overrides <c>Equals</c>, for example), need a key such as their id, or
    /// <see cref="ReferenceKey.Of"/> for objects that have none: an item whose key changed is drawn as a new one, and
    /// when items share a key, what's on the page inside one, such as text typed into an unbound field, can end up in
    /// another.</summary>
    [Parameter]
    public Func<TItem, object>? KeySelector { get; set; }

    /// <summary>Raised when the user moves an item; apply it to <see cref="Items"/>, as
    /// <see cref="SortableMove{TItem}.ApplyTo"/> does. A move from another list of the <see cref="MoveGroup"/> is
    /// raised here, on the list it goes to, and not on the list it leaves; apply it to both with
    /// <see cref="SortableMove{TItem}.ApplyBetween"/>.</summary>
    [Parameter]
    public EventCallback<SortableMove<TItem>> OnMove { get; set; }

    /// <summary>Asked while an item is dragged over a place, before a move is made, and as an item's handle menu
    /// opens, about the place each of Move up, Move down, Move to start and Move to end goes; the menu turns off a
    /// refused move without saying why. A refusal's reason shows beside the drop and is read out when a move is tried.
    /// A move from another list of the <see cref="MoveGroup"/> is checked here, on the list it goes to, and not on the
    /// list it leaves.</summary>
    [Parameter]
    public Func<SortableMove<TItem>, Task<MoveCheck>>? CanMove { get; set; }

    /// <summary>Which items the user can move; without it, all of them. One that can't move, such as a locked or
    /// approved one, has no handle, so no drag, key or menu moves it in this list or to another of the
    /// <see cref="MoveGroup"/>, and its content lines up with the others'. The others can still move past it, which
    /// changes its place; refuse such a move with <see cref="CanMove"/> to hold it where it is.
    /// <see cref="MoveAsync"/> moves it all the same. It runs as each item renders, so keep it fast.</summary>
    [Parameter]
    public Func<TItem, bool>? ItemMovable { get; set; }

    /// <summary>A name shared by the lists an item can move between, such as a board's columns. An item moves to
    /// another list in its group by a drag, by Left or Right on its handle, or from its handle's menu, and
    /// <see cref="MoveListId"/> tells the lists apart in <see cref="OnMove"/>. A <see cref="TbDataGrid{TItem}"/> with
    /// the same <c>MoveGroup</c> is one of the lists too, and so is each open column of a <see cref="TbKanban{TItem}"/>
    /// with it. A <see cref="TbTreeView{TItem, TKey}"/> with that <c>MoveGroup</c> is one list too, which Left and
    /// Right pass over; it checks and raises an item moved into it as a <see cref="TreeMove{TItem}"/>. A
    /// <see cref="TbDropZone{TItem}"/> with that <c>MoveGroup</c> takes one item at a time, which Left and Right pass
    /// over too; its <c>Accepts</c> and <c>OnMove</c> answer for an item moved into it. The lists must have the same
    /// item type.</summary>
    [Parameter]
    public string? MoveGroup { get; set; }

    /// <summary>Names this list in a move's <see cref="SortableMove{TItem}.FromList"/> and
    /// <see cref="SortableMove{TItem}.ToList"/>, such as a column's id. Required with a <see cref="MoveGroup"/>, and
    /// unique within it.</summary>
    [Parameter]
    public string? MoveListId { get; set; }

    /// <summary>Lays the items out in a row instead of a column, such as tags or thumbnails. A drag points to the
    /// nearest item, Left and Right move an item one place in reading order, and in a <see cref="MoveGroup"/> Up and
    /// Down move it to the previous or next list.</summary>
    [Parameter]
    public bool Row { get; set; }

    /// <summary>Lets the items wrap onto more lines when they don't fit. With <see cref="Row"/>, they wrap into a grid
    /// of cards; without it, a column wraps into more columns when its root has a fixed height (a block-size, not only
    /// a maximum). A drag points to the nearest item, on another line too.</summary>
    [Parameter]
    public bool Wrap { get; set; }

    /// <summary>Turns off the handles, so the order can't change.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words the move handles show and say to screen readers: their names, hint and menu, and what is
    /// read out after a move. Each one left null uses the app's text.</summary>
    [Parameter]
    public SortableLabels Labels { get; set; } = new();

    /// <summary>A label the list's use is counted under, such as <c>"rule-order"</c>, through the <c>Trailblazor</c>
    /// meter: shown when it renders, and used with the action <c>move</c> and the input <c>pointer</c> or
    /// <c>keyboard</c> each time the user moves an item, or <c>refuse</c> when <see cref="CanMove"/> refuses the move.
    /// Which item is never recorded. It names the list, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private SortableGroups Groups { get; set; } = default!;

    // The group this list last joined, so a new MoveGroup leaves the old one.
    private string? _joined;

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private ItemMover<TItem> Mover => _mover ??= new(Announcer, Localizer, () => _refused = true);

    /// <summary>Moves the item at <paramref name="from"/> to <paramref name="to"/>, as the user would, for an app's own
    /// buttons such as "Move up": it asks <see cref="CanMove"/>, raises <see cref="OnMove"/> and says what moved.
    /// Returns whether the item moved.</summary>
    public async Task<bool> MoveAsync(int from, int to)
    {
        var moved = await Mover.MoveAsync(() => Items, from, to, CanMove, OnMove, TextOf, Labels.Moved, MoveListId);
        if (moved)
        {
            StateHasChanged();
        }

        return moved;
    }

    /// <summary>Finds the item a <see cref="TbContextMenu"/> around the list opened on: each item carries its key as
    /// <c>data-context-key</c>, so pass the menu's <see cref="ContextMenuContext.Key"/>. Returns false when the menu
    /// opened outside the items, or on one that's gone. Keys are unique only within one list, so a list, grid or tree
    /// inside an item needs a context menu of its own.</summary>
    public bool TryGetItem(string? contextKey, [MaybeNullWhen(false)] out TItem item)
    {
        var at = contextKey is null ? -1 : IndexOf(contextKey);
        item = at < 0 ? default : Items[at];
        return at >= 0;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (ItemTemplate is null)
        {
            throw new InvalidOperationException($"{nameof(TbSortable<TItem>)} needs an {nameof(ItemTemplate)}.");
        }

        if (MoveGroup is not null && string.IsNullOrEmpty(MoveListId))
        {
            throw new InvalidOperationException($"{nameof(TbSortable<TItem>)} in a {nameof(MoveGroup)} needs a "
                + $"{nameof(MoveListId)}, which names it in moves between the group's lists.");
        }

        _joined = Groups.Rejoin(_joined, MoveGroup, this, () => new InvalidOperationException(
            $"{nameof(TbSortable<TItem>)} \"{MoveListId}\" shares its {nameof(MoveListId)} with another list of the "
            + $"group \"{MoveGroup}\"; give each list its own."));
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (_focusHeld && _held is not null)
        {
            _focusHeld = false;
            await FocusHandleAsync(_held);
        }

        if (!firstRender)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/sortable.js");
            if (_disposed)
            {
                return;
            }

            _events = DotNetObjectReference.Create(new SortableEvents(DispatchExceptionAsync, OnDragOverAsync,
                OnDropAsync, OnKeyAsync, OnDragOverListAsync, OnDropListAsync, OnListKeyAsync, OnView, OnHold)
            {
                Name = () => Label,
            });
            var handle = await module.InvokeAsync<IJSObjectReference?>("attachSortable", _list, _events);
            if (handle is not null && _disposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the list went with it.
        }
    }

    // The board that owns this list, such as a Kanban whose column it is.
    private ISortableBoard? Board => Groups.BoardOf(MoveGroup, MoveListId);

    // A board's lists share their ids, so items with different keys never have the same one.
    private KeyIds Ids => Board?.Ids ?? _ids;

    // A board sets the height of every item in its lists, which then draw only the items near the view.
    private float? ItemSize => Board?.ItemSize;

    private string? ItemSizeText => ItemSize?.ToString(CultureInfo.InvariantCulture);

    private string? ItemSizeStyle => ItemSize is null ? null : $"--_tb-sortable-item-size: {ItemSizeText}px";

    // The items to draw: every one, or with an item size those in view, with the held item and its neighbors, so focus
    // and the move keys always have an item to land on. A static page draws all.
    private IEnumerable<int> ShownIndexes()
    {
        if (ItemSize is null || !RendererInfo.IsInteractive)
        {
            return Enumerable.Range(0, Items.Count);
        }

        return _window.Shown(Items.Count, _held is null ? [] : [Keys().IndexOf(_held)]);
    }

    private void OnView(int start, int count)
    {
        if (_window.Move(start, count))
        {
            StateHasChanged();
        }
    }

    private void OnHold(string id)
    {
        var ids = Ids;
        var key = Keys().Find(key => ids.IdOf(key) == id);
        if (key is not null && !Equals(key, _held))
        {
            _held = key;
            StateHasChanged();
        }
    }

    // A move from a key or the handle's menu keeps focus on the item, so it's held before the move draws its new place.
    private void Hold(int from)
    {
        if (from >= 0 && from < Items.Count)
        {
            _held = Keys()[from];
        }
    }

    private object KeyOf(TItem item) => KeySelector?.Invoke(item) ?? item!;

    // Each item's key, in order. Of items with the same key, such as two blank strings, those after the first are told
    // apart by their number among them.
    private List<object> Keys()
    {
        Dictionary<object, int> seen = [];
        List<object> keys = [];
        foreach (var key in Items.Select(KeyOf))
        {
            var before = seen.GetValueOrDefault(key);
            keys.Add(before == 0 ? key : new RepeatedKey(key, before));
            seen[key] = before + 1;
        }

        return keys;
    }

    private sealed record RepeatedKey(object Key, int Before);

    // The key of an item that was moved to a place, or the item's own if the app put it elsewhere.
    private object KeyAt(int place, object key) =>
        place < Items.Count && Equals(KeyOf(Items[place]), key) ? Keys()[place] : key;

    private int IndexOf(string id)
    {
        var ids = Ids;
        return Keys().FindIndex(key => ids.IdOf(key) == id);
    }

    private bool IsMovable(TItem item) => ItemMovable?.Invoke(item) != false;

    // Whether the user can move the item at this index. The script may ask about one that's gone or locked by now.
    private bool CanUserMove(int from) => !Disabled && from >= 0 && from < Items.Count && IsMovable(Items[from]);

    private string TextOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    // The other lists of this list's group that take its items, data grids and tree views included.
    private IEnumerable<IMoveList<TItem>> Peers => Groups.Peers(MoveGroup, this);

    private IMoveList<TItem>? Peer(string listId) => Peers.FirstOrDefault(list => list.ListId == listId);

    string? ISortableGroupMember.ListId => MoveListId;

    string IMoveList<TItem>.MoveLabel => Label;

    bool IMoveList<TItem>.TakesItems => !Disabled;

    IReadOnlyList<TItem> IFlatMoveList<TItem>.MoveItems => Items;

    // Where an item dropped before or after the target lands in this list, or at its end with no target.
    int? IFlatMoveList<TItem>.SlotOf(string? targetId, bool before) =>
        targetId is null ? Items.Count : IndexOf(targetId) is >= 0 and var index ? index + (before ? 0 : 1) : null;

    // An item that came by a key or a menu keeps focus, so it's held, and drawn even when it's out of view.
    Task IFlatMoveList<TItem>.TookAsync(TItem item, int at, bool follow, bool focus)
    {
        if (follow)
        {
            _held = KeyAt(at, KeyOf(item));
            _focusHeld = focus;
            StateHasChanged();
        }

        return Task.CompletedTask;
    }

    string IFlatMoveList<TItem>.IdAt(int at, TItem item) => Ids.IdOf(KeyAt(at, KeyOf(item)));

    // The handle's menu offers each other list of the group, and choosing one moves the item to the end of that list.
    private IReadOnlyList<MoveChoice> MoveTargets(string id) => MoveHandle.ListChoices(Peers, Labels.MoveToList,
        Localizer, (peer, args) => UserTransferAsync(IndexOf(id), peer, MoveSpot.End,
            ControlTelemetry.InputOf(args), follow: true));

    // A plain column's handle takes the hint MoveHandle gives every handle.
    private string? HandleHint => MoveGroup is not null ? Labels.GroupHint ?? Labels.Hint
            ?? Localizer[Row ? TbStrings.SortableRowGroupHint : TbStrings.SortableGroupHint]
        : Row ? Labels.Hint ?? Localizer[TbStrings.SortableRowHint] : null;

    private string HandleLabel(TItem item) =>
        string.Format(CultureInfo.CurrentCulture, Labels.Handle ?? Localizer[TbStrings.SortableHandle], TextOf(item));

    private Task<MoveCheck> OnDragOverAsync(string id, string targetId, bool before) =>
        CanUserMove(IndexOf(id)) && ItemMover<TItem>.DropIndex(IndexOf(id), IndexOf(targetId), before) is { } to
            ? Mover.CheckAsync(Items, IndexOf(id), to, CanMove, MoveListId) : Task.FromResult(new MoveCheck(false));

    private Task OnDropAsync(string id, string targetId, bool before) =>
        ItemMover<TItem>.DropIndex(IndexOf(id), IndexOf(targetId), before) is { } to
            ? UserMoveAsync(IndexOf(id), to, "pointer", follow: false) : Task.CompletedTask;

    private Task OnKeyAsync(string id, string key) =>
        IndexOf(id) is >= 0 and var index && ItemMover<TItem>.TargetOf(key, index, Items.Count) is { } to
            ? UserMoveAsync(index, to, "keyboard", follow: true) : Task.CompletedTask;

    private Task<MoveCheck> OnDragOverListAsync(string id, string listId, string? targetId,
        TreeMovePosition position) => CanUserMove(IndexOf(id)) && Peer(listId) is { } peer
        ? ItemMover<TItem>.CheckAsync(Items, IndexOf(id), MoveListId, peer, new(targetId, position), Keeps(peer))
        : Task.FromResult(new MoveCheck(false));

    // Whether a move to peer takes the item off this list's board.
    private bool LeavesBoard(IMoveList<TItem> peer) =>
        Board is { } board && Groups.BoardOf(MoveGroup, peer.ListId) != board;

    // Why this list's board holds an item back from peer by its own limits, before peer is asked, or null.
    private string? Keeps(IMoveList<TItem> peer) => LeavesBoard(peer) ? Board!.Keeps(MoveListId!, peer.ListId) : null;

    private Task OnDropListAsync(string id, string listId, string? targetId, TreeMovePosition position) =>
        Peer(listId) is { } peer
            ? UserTransferAsync(IndexOf(id), peer, new(targetId, position), "pointer", follow: false)
            : Task.CompletedTask;

    // Left and Right, or Up and Down in a row, keep the item at its place in the previous or next list, or put it at
    // the end of a shorter one. The script sends them only toward another sortable list or a grid.
    private async Task<string?> OnListKeyAsync(string id, string listId)
    {
        if (IndexOf(id) is not (>= 0 and var index) || Peer(listId) is not IFlatMoveList<TItem> peer)
        {
            return null;
        }

        var (item, to) = (Items[index], Math.Min(index, peer.MoveItems.Count));
        return await UserTransferAsync(index, peer, MoveSpot.AtSlot(to), "keyboard", follow: true, focus: false)
            ? peer.IdAt(to, item) : null;
    }

    private async Task<bool> UserTransferAsync(int from, IMoveList<TItem> peer, MoveSpot spot, string input,
        bool follow, bool focus = true)
    {
        try
        {
            _refused = false;
            IReadOnlyList<string> broken = LeavesBoard(peer) ? Board!.Breaks(MoveListId!, peer.ListId) : [];
            if (!CanUserMove(from) || !await Mover.TransferAsync(() => Items, from, MoveListId, peer, spot,
                Keeps(peer), follow, TextOf, Labels.MovedToList, input, focus))
            {
                CountRefusal();
                return false;
            }

            foreach (var message in broken)
            {
                Announcer.Polite(message);
            }

            Count("move", input);
            return true;
        }
        finally
        {
            _answered++;
            StateHasChanged();
        }
    }

    // A move chosen from the handle's menu names the item, which is found where it is now. A key or the menu keeps
    // focus with the item, since the menu's button may be drawn anew; a drop leaves focus where it is.
    private Task UserMoveAsync(string id, int to, string input) =>
        UserMoveAsync(IndexOf(id), to, input, follow: true);

    private async Task UserMoveAsync(int from, int to, string input, bool follow)
    {
        try
        {
            if (follow)
            {
                Hold(from);
            }

            var held = _held;
            var key = from >= 0 && from < Items.Count ? KeyOf(Items[from]) : null;
            _refused = false;
            if (!CanUserMove(from) || !await MoveAsync(from, to))
            {
                CountRefusal();
                return;
            }

            Count("move", input);
            if (follow)
            {
                // The user may have gone to another item while the app answered.
                _held = Equals(_held, held) ? KeyAt(to, key!) : _held;
                FocusHeldAfterRender();
            }
        }
        finally
        {
            _answered++;
            StateHasChanged();
        }
    }

    private void CountRefusal()
    {
        if (_refused)
        {
            Count("refuse");
        }
    }

    // The board that owns the list counts what the user does with its items too.
    private void Count(string action, string? input = null)
    {
        Telemetry.Used(TelemetryName, action, input);
        Board?.Used(action, input);
    }

    // Keys the spacer that stands for the items left out, apart from any item's key.
    private sealed record Gap(int Start);

    // Another list joined or left the group, which the handles' menus offer.
    void ISortableGroupMember.GroupChanged() => _ = InvokeAsync(StateHasChanged);

    // Blazor may move the item's element to its new place, taking focus off its handle, and a move chosen from a menu
    // draws only once the click is handled, so the handle gets focus back after the render that draws it there.
    private void FocusHeldAfterRender()
    {
        _focusHeld = true;
        StateHasChanged();
    }

    private async Task FocusHandleAsync(object key)
    {
        if (_handle is null)
        {
            return;
        }

        try
        {
            await _handle.InvokeVoidAsync("focusHandle", Ids.IdOf(key));
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the list went with it.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        Groups.Leave(_joined, this);

        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }

        _events?.Dispose();
    }
}

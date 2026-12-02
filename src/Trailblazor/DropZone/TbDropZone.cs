using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A place to drop one item, such as a slot, a trash target or a cell, rather than a list to put items in
/// order. It joins a move group, so an item reaches it by a drag or from its handle's menu in a
/// <see cref="TbSortable{TItem}"/>, <see cref="TbDataGrid{TItem}"/>, <see cref="TbKanban{TItem}"/> or
/// <see cref="TbTreeView{TItem, TKey}"/> of the group. The zone doesn't take the item itself: <see cref="Accepts"/> can
/// refuse it, and <see cref="OnMove"/> asks the app to put it where it belongs, such as in <see cref="Item"/>.</summary>
/// <typeparam name="TItem">The type of the items, the same as the other lists' of the group.</typeparam>
public sealed partial class TbDropZone<TItem> : TbComponentBase, IDropZone<TItem>
    where TItem : class
{
    // The held item's key in the script's calls; the zone holds at most one.
    private const string HeldKey = "item";

    private ElementReference _root;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<SortableEvents>? _events;
    private ItemMover<TItem>? _mover;
    private ControlTelemetry? _telemetry;
    private bool _disposed;
    // Counts the moves out of the zone the user asked for that the app has answered, so a test can wait for its own.
    private int _answered;
    // Whether the list the held item went to refused it.
    private bool _refused;
    // Whether focus goes to the zone after the next render, following an item moved in by a key or a menu.
    private bool _focus;
    // The group this zone last joined, so a new MoveGroup leaves the old one.
    private string? _joined;

    /// <summary>The zone's accessible name, such as "Trash". It also names the zone in the other lists' handle menus,
    /// as in "Move to Trash", and in what is read out after a move into it.</summary>
    [Parameter, EditorRequired]
    public string Label { get; set; } = "";

    /// <summary>The group whose lists' items can move into the zone: the <c>Group</c> of
    /// <see cref="TbSortable{TItem}"/> lists, or the <c>MoveGroup</c> of data grids, Kanban boards and tree views.
    /// Left and Right on a sortable list's handle pass over the zone, which the handle's menu reaches
    /// instead.</summary>
    [Parameter, EditorRequired]
    public string? MoveGroup { get; set; }

    /// <summary>Names this zone in a move's <see cref="SortableMove{TItem}.ToList"/>, and in
    /// <see cref="SortableMove{TItem}.FromList"/> when the item it holds moves out. Unique within the
    /// <see cref="MoveGroup"/>.</summary>
    [Parameter, EditorRequired]
    public string? MoveListId { get; set; }

    /// <summary>The item the zone holds, or null when it's empty. A slot sets it in <see cref="OnMove"/>, and its
    /// handle can then drag it, or move it from its menu, to another list of the group. A target that keeps nothing,
    /// such as a trash target, leaves it null.</summary>
    [Parameter]
    public TItem? Item { get; set; }

    /// <summary>What <see cref="Item"/> shows beside its handle. Without it, the item shows its
    /// <see cref="ItemLabel"/>.</summary>
    [Parameter]
    public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>What the zone shows while <see cref="Item"/> is null, such as "Drop a photo here".</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>The name of <see cref="Item"/> for its handle's label and the announcement after it moves out.
    /// Defaults to <see cref="object.ToString"/>. When it's set, the test helpers find the item by it.</summary>
    [Parameter]
    public Func<TItem, string>? ItemLabel { get; set; }

    /// <summary>Asked while an item is dragged over the zone and before one moves in, whether the zone takes it. A
    /// refusal's reason shows under the zone during a drag and is read out. Without it, the zone takes every item,
    /// even when it already holds one, so <see cref="OnMove"/> decides what happens to the item it held.</summary>
    [Parameter]
    public Func<TItem, MoveCheck>? Accepts { get; set; }

    /// <summary>Raised when an item moves into the zone. Its <see cref="SortableMove{TItem}.FromList"/> and
    /// <see cref="SortableMove{TItem}.From"/> say where it came from, so the app takes it out of that list, and
    /// <see cref="SortableMove{TItem}.To"/> is 0. A move of the held item out of the zone is raised on the list it goes
    /// to, with this zone's <see cref="MoveListId"/> as its <c>FromList</c> and a <c>From</c> of 0.</summary>
    [Parameter]
    public EventCallback<SortableMove<TItem>> OnMove { get; set; }

    /// <summary>Turns the zone off: it takes no items, and the handle of the item it holds is off.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The words the zone says to screen readers and the held item's handle shows. Each one left null uses
    /// the app's text.</summary>
    [Parameter]
    public DropZoneLabels Labels { get; set; } = new();

    /// <summary>A label the zone's use is counted under, such as <c>"trash"</c>, through the <c>Trailblazor</c> meter:
    /// shown when it renders, and used with the action <c>move</c> and the input <c>pointer</c> or <c>keyboard</c>
    /// each time an item moves into it or out of it, or <c>refuse</c> when <see cref="Accepts"/> refuses an item or
    /// the list its item goes to refuses it. Which item is never recorded. It names the zone, never the user.
    /// </summary>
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

    private ControlTelemetry Telemetry => _telemetry ??= new(Services, GetType());

    private ItemMover<TItem> Mover => _mover ??= new(Announcer, Localizer, () => _refused = true);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(MoveGroup) || string.IsNullOrEmpty(MoveListId))
        {
            throw new InvalidOperationException($"{nameof(TbDropZone<TItem>)} needs a {nameof(MoveGroup)}, the group "
                + $"whose items it takes, and a {nameof(MoveListId)}, which names it in moves.");
        }

        if (string.IsNullOrWhiteSpace(Label))
        {
            throw new InvalidOperationException($"{nameof(TbDropZone<TItem>)} needs a {nameof(Label)}, which names it "
                + "in the other lists' menus and in what is read out.");
        }

        _joined = Groups.Rejoin(_joined, MoveGroup, this, () => new InvalidOperationException(
            $"{nameof(TbDropZone<TItem>)} \"{MoveListId}\" shares its {nameof(MoveListId)} with another list of the "
            + $"group \"{MoveGroup}\"; give each list its own."));
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (_focus)
        {
            _focus = false;
            await FocusAsync();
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

            // The held item has no place to move to within the zone, so only drags to the other lists are heard.
            _events = DotNetObjectReference.Create(new SortableEvents(DispatchExceptionAsync,
                (_, _, _) => Task.FromResult(new MoveCheck(false)), (_, _, _) => Task.CompletedTask,
                (_, _) => Task.CompletedTask, OnDragOverListAsync, OnDropListAsync)
            {
                Name = () => Label,
            });
            var handle = await module.InvokeAsync<IJSObjectReference?>("attachSortable", _root, _events);
            if (handle is not null && _disposed)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the zone went with it.
        }
    }

    private IReadOnlyList<TItem> Held => Item is null ? [] : [Item];

    private string TextOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    private string HandleLabel(TItem item) =>
        string.Format(CultureInfo.CurrentCulture, Labels.Handle ?? Localizer[TbStrings.SortableHandle], TextOf(item));

    private IEnumerable<IMoveList<TItem>> Peers => Groups.Peers(MoveGroup, this);

    private IMoveList<TItem>? Peer(string listId) => Peers.FirstOrDefault(list => list.ListId == listId);

    string? ISortableGroupMember.ListId => MoveListId;

    string IMoveList<TItem>.MoveLabel => Label;

    bool IMoveList<TItem>.TakesItems => !Disabled;

    void ISortableGroupMember.GroupChanged() => _ = InvokeAsync(StateHasChanged);

    MoveCheck IDropZone<TItem>.Check(TItem item) => Accepts?.Invoke(item) ?? MoveCheck.Allow;

    string IDropZone<TItem>.Said(string text) => string.Format(CultureInfo.CurrentCulture,
        Labels.Moved ?? Localizer[TbStrings.DropZoneMoved], text, Label);

    void IDropZone<TItem>.Refused() => Telemetry.Used(TelemetryName, "refuse");

    void IDropZone<TItem>.Took(bool follow, string input)
    {
        Telemetry.Used(TelemetryName, "move", input);
        if (follow)
        {
            _focus = true;
            StateHasChanged();
        }
    }

    // The held item's handle menu offers each other list of the group, and choosing one moves the item to its end.
    private IReadOnlyList<MoveChoice> MoveTargets() => MoveHandle.ListChoices(Peers, Labels.MoveToList, Localizer,
        (peer, args) => UserTransferAsync(peer, MoveSpot.End, args.Detail > 0 ? "pointer" : "keyboard", follow: true));

    private Task<MoveCheck> OnDragOverListAsync(string id, string listId, string? targetId,
        TreeMovePosition position) => !Disabled && Peer(listId) is { } peer
        ? ItemMover<TItem>.CheckAsync(Held, 0, MoveListId, peer, new(targetId, position), keeps: null)
        : Task.FromResult(new MoveCheck(false));

    private Task OnDropListAsync(string id, string listId, string? targetId, TreeMovePosition position) =>
        Peer(listId) is { } peer
            ? UserTransferAsync(peer, new(targetId, position), "pointer", follow: false)
            : Task.CompletedTask;

    private async Task UserTransferAsync(IMoveList<TItem> peer, MoveSpot spot, string input, bool follow)
    {
        try
        {
            _refused = false;
            if (Disabled || !await Mover.TransferAsync(() => Held, 0, MoveListId, peer, spot, keeps: null, follow,
                TextOf, Labels.MovedToList, input))
            {
                if (_refused)
                {
                    Telemetry.Used(TelemetryName, "refuse");
                }

                return;
            }

            Telemetry.Used(TelemetryName, "move", input);
        }
        finally
        {
            _answered++;
            StateHasChanged();
        }
    }

    // Focus follows an item that came by a key or a menu: to its handle when the zone shows it, or else to the zone.
    private async Task FocusAsync()
    {
        try
        {
            if (Item is not null && _handle is not null)
            {
                await _handle.InvokeVoidAsync("focusHandle", HeldKey);
            }
            else
            {
                await _root.FocusAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the zone went with it.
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

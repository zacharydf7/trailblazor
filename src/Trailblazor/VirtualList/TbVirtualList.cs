using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

/// <summary>A long list of items that draws only those near the view, such as a feed of trail reports. Items can be any
/// height. Screen readers and keyboards get the WAI-ARIA feed pattern: Page Down and Page Up move between items.
/// </summary>
public partial class TbVirtualList<TItem>
{
    private ElementReference _feed;
    private Virtualize<VirtualItem<TItem>>? _virtualize;
    // Set once the script has attached; the feed's keys and ScrollToAsync work from then on, and the script's
    // data-ready says so.
    private IJSObjectReference? _handle;
    private int _total;
    private readonly UncountedReach _reach = new();
    private readonly KeyIds _ids = new();
    // The items Virtualize was last given, those in view and a few past them, which TryGetItem looks through.
    private IReadOnlyList<VirtualItem<TItem>> _given = [];

    // The count Virtualize was last given, which with a page provider leaves room for a page past the items reached.
    private int _room;
    private int _loads;
    private bool _drawn;
    private bool _disposed;
    // The items Virtualize was last given, some of which can stay in view when the next ones fail to load.
    private Exception? _failure;
    // A ScrollToAsync call made before the script attached, which waits for it and for Noted, the browser's record of
    // what had focus at the call. Its callers wait on _scrolled.
    private (int Index, bool Focus, Task Noted)? _waitingScroll;
    private TaskCompletionSource? _scrolled;
    // Set once the script attached and went to InitialIndex, or failed to; until then scrolls wait and the list hides.
    private bool _settled;

    /// <summary>Names the list for screen readers, such as "Trail reports". Required.</summary>
    [Parameter, EditorRequired]
    public string AriaLabel { get; set; } = "";

    /// <summary>The items, all in memory. Set only one of this, <see cref="ItemsProvider"/> and
    /// <see cref="PageProvider"/>. Before the page is interactive, including while it prerenders, every item is drawn,
    /// so for a very long list use a provider or turn prerendering off.</summary>
    [Parameter]
    public IReadOnlyList<TItem>? Items { get; set; }

    /// <summary>Loads the items in view as the list scrolls, such as from a database, and gives their total. Set only
    /// one of this, <see cref="Items"/> and <see cref="PageProvider"/>.</summary>
    [Parameter]
    public ItemsProviderDelegate<TItem>? ItemsProvider { get; set; }

    /// <summary>Loads the items in view as the list scrolls without counting them all, for when counting would be
    /// slow. It gives the items asked for and whether more follow them. While more follow, the list leaves room to
    /// scroll one page past the items loaded and loads that page as it comes into view. Until a page says no more
    /// follow, each item's <c>aria-setsize</c> is -1, which tells screen readers the count isn't known. Set only one of
    /// this, <see cref="Items"/> and <see cref="ItemsProvider"/>.</summary>
    [Parameter]
    public Func<ItemsProviderRequest, ValueTask<VirtualListPage<TItem>>>? PageProvider { get; set; }

    /// <summary>Draws one item.</summary>
    [Parameter]
    public RenderFragment<TItem>? ChildContent { get; set; }

    /// <summary>Drawn in place of an item while <see cref="ItemsProvider"/> or <see cref="PageProvider"/> loads it, and
    /// after a load that failed, until one succeeds.</summary>
    [Parameter]
    public RenderFragment<PlaceholderContext>? Placeholder { get; set; }

    /// <summary>Shown when there are no items.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>Names an item for screen readers, such as by its title. Without it, an item has no name, though screen
    /// readers still read its content.</summary>
    [Parameter]
    public Func<TItem, string>? ItemLabel { get; set; }

    /// <summary>What tells the items apart, such as an id; give each item a different one. Set it when items hold
    /// something of their own, such as a reply box, and can change places or have others added or removed above them.
    /// What the user typed, and focus, then stay with their item while it's drawn. Without it, both stay at the same
    /// place in the list, which then holds another item. A <see cref="TbContextMenu"/> around the list needs it too:
    /// each item carries it as <c>data-context-key</c>, and <see cref="TryGetItem"/> finds the item by it.</summary>
    [Parameter]
    public Func<TItem, object>? KeySelector { get; set; }

    /// <summary>The height an item is expected to have, in pixels, used until items are measured. Items can still be
    /// any height. Defaults to 50.</summary>
    [Parameter]
    public float ItemSize { get; set; } = 50;

    /// <summary>How many items to draw beyond each end of the view, so a quick scroll doesn't show gaps. Defaults to 3.
    /// </summary>
    [Parameter]
    public int OverscanCount { get; set; } = 3;

    /// <summary>The list's height, such as <c>24rem</c>, inside which it scrolls. Leave it null to let the page
    /// scroll.</summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>The position, from 0, of the item at the top of the view when the list opens, such as the first one
    /// not read yet: 0 by default, and a negative one throws. The list stays hidden until it is there, so it doesn't
    /// show the first items and then jump, even on a prerendered page. It applies once, when the list first becomes
    /// interactive, so give the list its items by then, such as by rendering it once they've loaded; later, use
    /// <see cref="ScrollToAsync"/>. A position past the last item opens the list at the top, as does a position more
    /// than a page past the first page of a <see cref="PageProvider"/>.</summary>
    [Parameter]
    public int InitialIndex { get; set; }

    [Inject]
    private JsModuleLoader Modules { get; set; } = default!;

    /// <summary>A label this list's use is counted under, such as <c>"trail-list"</c>, so the app can count how
    /// often people see it through the <c>Trailblazor</c> meter. Each call to <see cref="ItemsProvider"/> or
    /// <see cref="PageProvider"/> runs in a span and is timed in <c>trailblazor.load.duration</c> with the action
    /// <c>load</c>, one that throws counts in <c>trailblazor.control.failed</c>, and each retry counts in
    /// <c>trailblazor.control.used</c>. Controls that share a label count
    /// together; a control without one isn't counted. It names what the control shows, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    /// <summary>Raised when <see cref="ItemsProvider"/> or <see cref="PageProvider"/> fails. The list says so and
    /// offers to try again, and scrolling to other items tries again too. The failure is also logged as a
    /// warning.</summary>
    [Parameter]
    public EventCallback<Exception> OnLoadFailed { get; set; }

    /// <summary>The words it shows, in place of the app's text for the <see cref="TbStrings"/> keys.</summary>
    [Parameter]
    public VirtualListLabels Labels { get; set; } = new();

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    [Inject]
    private IAnnouncer Announcer { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    // Virtualize draws nothing until the browser has reported the view, and draws a provider's items only in the render
    // after it returns, so items are still on their way until one of them is drawn.
    private bool Loading => _loads > 0 || (RendererInfo.IsInteractive && Total > 0 && !_drawn);

    // A feed holds only articles, so a list with nothing to show, not even items on their way, is a group holding its
    // empty content, and one whose items failed to load is a group while it holds the Retry button.
    private string Role => _failure is null && (Total > 0 || Loading) ? "feed" : "group";

    private string LoadFailedText => Labels.LoadFailed ?? Localizer[TbStrings.VirtualListLoadFailed];

    // In-memory items are counted before Virtualize asks for them, so a static page has the total too.
    private int Total => Items?.Count ?? _total;

    // An item's aria-setsize, which is -1 while a page provider hasn't said where the items end.
    private int SetSize => PageProvider is not null && !_reach.Ended ? -1 : Total;

    // How far the list can scroll: its items, or while a page provider's end isn't known, a page past those reached.
    private int Room => SetSize < 0 ? _room : Total;

    private string ItemSizeText => ItemSize.ToString(CultureInfo.InvariantCulture);

    private bool Positioning => InitialIndex > 0 && InitialIndex < (Items?.Count ?? int.MaxValue) && !_settled
        && (RendererInfo.IsInteractive || AssignedRenderMode is not null);

    /// <summary>Scrolls the item at this position, from 0, into view, drawing it first if needed. Called before the
    /// list's script has attached, which the list marks with <c>data-ready</c>, it waits for the script and then
    /// scrolls; a later call made while it waits takes its place. It does nothing before the page is interactive, or
    /// before <see cref="ItemsProvider"/> has given the total. With a <see cref="PageProvider"/> that hasn't said where
    /// the items end, it can scroll as far as a page past the items loaded so far.</summary>
    /// <param name="index">The item's position.</param>
    /// <param name="focus">Whether to move focus to it too. If the user has gone on to another control by the time it's
    /// drawn, focus stays there.</param>
    /// <exception cref="ArgumentOutOfRangeException">The position is negative, or past the last item.</exception>
    public async Task ScrollToAsync(int index, bool focus = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (Items is not null || _total > 0)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Room);
        }

        if (_handle is not null && _settled)
        {
            await _handle.InvokeVoidAsync("scrollToIndex", index, focus);
        }
        else if (RendererInfo.IsInteractive && !_settled && !_disposed)
        {
            _waitingScroll = (index, focus,
                focus ? FocusScope.RememberFocusAsync(Modules, _feed) : Task.CompletedTask);
            _scrolled ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
            await _scrolled.Task;
        }
    }

    /// <summary>Finds the item a <see cref="TbContextMenu"/> around the list opened on: pass the menu's
    /// <see cref="ContextMenuContext.Key"/>. Returns false when the menu opened outside the items, or on one that's
    /// gone or no longer drawn, such as one scrolled out of view. Keys are unique only within one list, so a list, grid
    /// or tree inside an item needs a context menu of its own.</summary>
    /// <exception cref="InvalidOperationException">The list has no <see cref="KeySelector"/>.</exception>
    public bool TryGetItem(string? contextKey, [MaybeNullWhen(false)] out TItem item)
    {
        if (KeySelector is null)
        {
            throw new InvalidOperationException("TbVirtualList.TryGetItem needs a KeySelector, which gives the "
                + "list's items their keys.");
        }

        foreach (var given in _given)
        {
            if (IdOf(given.Item) == contextKey)
            {
                item = given.Item;
                return true;
            }
        }

        item = default;
        return false;
    }

    private string IdOf(TItem item) => _ids.IdOf(KeySelector!(item));

    // Two elements with one key would throw, so an item whose key is taken goes by its place too.
    private List<VirtualItem<TItem>> Place(IEnumerable<TItem> items, int start)
    {
        var taken = new HashSet<object>();
        return [.. items.Select((item, at) =>
        {
            var index = start + at;
            var key = KeySelector?.Invoke(item) ?? index;
            return new VirtualItem<TItem>(index, item, taken.Add(key) ? key : (key, index));
        })];
    }

    // Forgets the keys of the items given before, so a long list doesn't hold every key it has shown.
    private void Give(IReadOnlyList<VirtualItem<TItem>> items)
    {
        _given = items;
        if (KeySelector is not null)
        {
            _ids.Keep(items.Select(given => KeySelector(given.Item)).ToHashSet());
        }
    }

    /// <summary>Loads the items again, such as after the data behind <see cref="ItemsProvider"/> or
    /// <see cref="PageProvider"/> changed.</summary>
    public Task RefreshDataAsync()
    {
        _reach.Reset();
        return _virtualize?.RefreshDataAsync() ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(AriaLabel))
        {
            throw new InvalidOperationException($"{nameof(TbVirtualList<TItem>)} needs an {nameof(AriaLabel)}.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(InitialIndex);

        if ((Items is null ? 0 : 1) + (ItemsProvider is null ? 0 : 1) + (PageProvider is null ? 0 : 1) != 1)
        {
            throw new InvalidOperationException($"{nameof(TbVirtualList<TItem>)} needs {nameof(Items)}, an "
                + $"{nameof(ItemsProvider)} or a {nameof(PageProvider)}, and only one of them.");
        }

        if (Items is not null)
        {
            _failure = null;
        }
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        // Items given in memory may have changed in place, so the drawn ones are read again on every render.
        if (Items is not null && _virtualize is not null)
        {
            await _virtualize.RefreshDataAsync();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (!firstRender || !RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            var module = await Modules.ImportAsync("./_content/Trailblazor/virtual-list.js");
            if (_disposed)
            {
                return;
            }

            var handle = await module.InvokeAsync<IJSObjectReference?>("createVirtualList", _feed);
            if (_disposed && handle is not null)
            {
                await handle.DisposeHandleAsync();
                return;
            }

            _handle = handle;
            if (handle is not null && Positioning)
            {
                await handle.InvokeVoidAsync("scrollToIndex", InitialIndex, false, true);
            }

            while (handle is not null && !_disposed && _waitingScroll is { } waiting)
            {
                _waitingScroll = null;
                await waiting.Noted;
                if (!_disposed)
                {
                    await handle.InvokeVoidAsync("scrollToIndex", waiting.Index, waiting.Focus);
                }
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and the list went with it.
        }
        finally
        {
            ReleaseWaiting();
        }
    }

    // Shows a list that was hidden on its way to InitialIndex, and ends any ScrollToAsync calls still waiting.
    private void ReleaseWaiting()
    {
        _settled = true;
        _scrolled?.TrySetResult();
        _scrolled = null;
        if (InitialIndex > 0 && !_disposed)
        {
            StateHasChanged();
        }
    }

    // Virtualize gives an item without its place, so the items go through a provider that adds it, for aria-posinset.
    private async ValueTask<ItemsProviderResult<VirtualItem<TItem>>> ProvideAsync(ItemsProviderRequest request)
    {
        if (Items is { } items)
        {
            SetTotal(items.Count);
            var shown = Math.Max(0, Math.Min(request.Count, items.Count - request.StartIndex));
            Give(Place(Enumerable.Range(request.StartIndex, shown).Select(index => items[index]), request.StartIndex));
            return new(_given, items.Count);
        }

        _loads++;
        _drawn = false;
        StateHasChanged();
        var drawsNothing = true;
        var call = Telemetry.StartCall(TelemetryName, "load");
        try
        {
            IEnumerable<TItem> found;
            int total;
            if (PageProvider is { } pages)
            {
                var page = await pages(request);
                found = page.Items;
                _reach.Take(request.StartIndex, page.Items.Count, page.HasMore);
                SetTotal(_reach.Reached);
                _room = _reach.Room(request.Count);
                total = _reach.VirtualizeCount(request.Count);
            }
            else
            {
                var result = await ItemsProvider!(request);
                SetTotal(result.TotalItemCount);
                (found, total) = (result.Items, result.TotalItemCount);
            }

            var loaded = Place(found, request.StartIndex);
            drawsNothing = loaded.Count == 0;
            if (!request.CancellationToken.IsCancellationRequested)
            {
                _failure = null;
                Give(loaded);
            }

            call?.Finish(request.CancellationToken.IsCancellationRequested ? "canceled" : "succeeded", loaded.Count);
            return new(loaded, total);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested)
        {
            call?.Finish("canceled");
            // Virtualize ignores a cancellation only when it carries its own token, and throws anything else on its next
            // render.
            throw new OperationCanceledException(request.CancellationToken);
        }
        catch (Exception exception)
        {
            call?.Finish("failed", failure: exception);
            await ShowLoadFailedAsync(exception);
            // Virtualize keeps the items it has when a load ends as canceled.
            throw new OperationCanceledException(request.CancellationToken);
        }
        finally
        {
            _loads--;
            // A load that failed or gave no items has nothing to draw, so it ends the wait here. One that Virtualize
            // canceled is left to the load that replaced it.
            if (drawsNothing && !request.CancellationToken.IsCancellationRequested)
            {
                _drawn = true;
            }

            StateHasChanged();
        }
    }

    private async Task ShowLoadFailedAsync(Exception exception)
    {
        _failure = exception;
        Telemetry.Failed(TelemetryName, AriaLabel, "load", exception);
        Announcer.Polite(LoadFailedText);
        StateHasChanged();
        await OnLoadFailed.InvokeAsync(exception);
    }

    // The message stays while the items load again, so its button keeps focus and shows that it's busy. Once they load,
    // the script moves focus to the list, since the button is gone.
    private async Task RetryAsync(MouseEventArgs args)
    {
        Telemetry.Clicked(TelemetryName, args, "retry");
        await _virtualize!.RefreshDataAsync();
    }

    // Called as Virtualize draws an item, so the list stops being busy in the render that shows the items it
    // waited for.
    private void MarkDrawn()
    {
        if (!_drawn && RendererInfo.IsInteractive)
        {
            _drawn = true;
            StateHasChanged();
        }
    }

    private void SetTotal(int total)
    {
        if (total != _total)
        {
            _total = total;
            StateHasChanged();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _scrolled?.TrySetResult();
        if (_handle is not null)
        {
            await _handle.DisposeHandleAsync();
        }
    }
}

// An item with its place in the list, and what its element is keyed by.
internal readonly record struct VirtualItem<TItem>(int Index, TItem Item, object Key);

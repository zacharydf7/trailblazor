using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Trailblazor.PdfViewer;

/// <summary>
/// Displays a PDF. Scrolling, zooming, rendering and dragging all run in the browser, so they keep working at full
/// speed over a slow circuit. Only commands and finished changes cross it. Drive it from code through a
/// <see cref="PdfViewerController"/>.
/// </summary>
public partial class TbPdfViewer
{
    private const double ZoomStep = 1.25;
    private static readonly PdfViewerOptions DefaultOptions = new();

    /// <summary>The controller used when the application doesn't pass one, which only the toolbar reaches.</summary>
    private readonly PdfViewerController _ownController = new();
    /// <summary>Canceled when the viewer is disposed, which stops an attach still in progress.</summary>
    private readonly CancellationTokenSource _disposing = new();
    private ElementReference _host;
    private IViewerBackend? _backend;
    private PdfViewerController? _attachedController;
    private PdfSource? _openedSource;
    private PdfViewerOptions? _sentOptions;
    private ViewerLabelTexts? _sentLabels;
    private ViewerSubscriptions _sentSubscriptions;
    /// <summary>The layout the browser has, which starts as the continuous one.</summary>
    private PdfLayout _sentLayout = PdfLayout.Continuous;
    private bool _sentReadOnly;
    /// <summary>The ID of the keyboard scope element last sent, or null when none was.</summary>
    private string? _sentKeyboardScopeId;
    /// <summary>
    /// The regions the browser has, as far as .NET knows: those last sent, with the user's changes since.
    /// </summary>
    private Dictionary<string, PdfRegion> _knownRegions = [];
    /// <summary>The sequence of the latest change the browser has reported.</summary>
    private long _lastSequence;
    /// <summary>
    /// The value of <see cref="SelectedRegionId"/> last acted on, kept to tell when the parameter changes.
    /// </summary>
    private string? _requestedSelectedId;
    /// <summary>The region selected in the browser, as far as .NET knows: the one last sent or reported.</summary>
    private string? _knownSelectedId;
    /// <summary>
    /// Whether the application has asked for <see cref="_selectionToSend"/> and it hasn't been sent yet. It's sent
    /// after the regions, and the parameter can change again before then: removing the selected region or opening a
    /// document makes the browser report that nothing is selected, and a bound value follows that report.
    /// </summary>
    private bool _selectionWaiting;
    private string? _selectionToSend;
    /// <summary>
    /// Whether the browser has reported a selection since the waiting one was asked for. If it has, a parameter that
    /// has come back to the known selection is a bound value following that report, and the request still stands. If
    /// it hasn't, the application has taken its request back.
    /// </summary>
    private bool _reportedWhileWaiting;
    /// <summary>
    /// Whether a document has been asked for and hasn't loaded yet. Region changes arriving meanwhile were made in the
    /// document before it, which has gone.
    /// </summary>
    private bool _awaitingDocument;
    /// <summary>
    /// Canceled when the document changes or the viewer is disposed, which is when the browser discards its drafts,
    /// so a handler still deciding on one finds out.
    /// </summary>
    private CancellationTokenSource _draftsDiscarded = new();
    /// <summary>The latest sending of changes, which may still be waiting on the browser.</summary>
    private Task _sendingChanges = Task.CompletedTask;
    /// <summary>The document being opened, timed until the browser reports it open or failed.</summary>
    private TelemetryCall? _load;
    /// <summary>The ID the open stream source is served under, or null when the source isn't a stream.</summary>
    private string? _servedStream;
    private bool _disposed;

    [Inject] private IJSRuntime JS { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>The document to display. Setting an equivalent source doesn't reopen it.</summary>
    [Parameter] public PdfSource? Source { get; set; }

    /// <summary>
    /// The page to show when a document opens. Changing it doesn't move a document that's already open, so use
    /// <see cref="PdfViewerController.GoToPageAsync"/> for that.
    /// </summary>
    [Parameter] public int InitialPage { get; set; } = 1;

    /// <summary>
    /// How the pages are laid out. <see cref="PdfLayout.Continuous"/>, the default, scrolls through every page, and
    /// <see cref="PdfLayout.SinglePage"/> shows one page at a time. Changing it rebuilds the pages, keeping the current
    /// page, and ends any gesture in progress.
    /// </summary>
    [Parameter] public PdfLayout Layout { get; set; } = PdfLayout.Continuous;

    /// <summary>
    /// Whether the viewer shows its toolbar. With it off, the controller's methods still work, so an app can build its
    /// own.
    /// </summary>
    [Parameter] public bool ShowToolbar { get; set; } = true;

    /// <summary>
    /// How the viewer behaves. Changing it takes effect at once, without ending a gesture in progress.
    /// </summary>
    [Parameter] public PdfViewerOptions? Options { get; set; }

    /// <summary>
    /// Keeps the user from selecting, drawing and editing regions, for example while a dialog is open. Regions with
    /// <see cref="PdfRegion.EditableWhenReadOnly"/> set are the exception: the user can still select and edit
    /// those. Regions, the selection and the tool stay as they are, and the tool works again as soon as this is false.
    /// Your own changes through <see cref="Regions"/> and the controller still apply.
    /// </summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>
    /// An element of your page, such as a panel beside the viewer, where the keys that move and resize regions also
    /// work while focus is there: <see cref="PdfViewerOptions.KeyboardMoveModifier"/> with an arrow key, with or
    /// without Shift. They act on the selected region, with the select or draw tool, and they also work while nothing
    /// on the page has focus, or when something in the element has canceled the key's default action. Keys pressed in a
    /// field that uses arrow keys itself, such as a text box, are left alone, and so is a key you stop from propagating
    /// before it reaches the element, or before it reaches the document for a key pressed while nothing has focus.
    /// Without it, those keys work only on a focused region in the viewer. Capture the element with <c>@ref</c>, which
    /// is set after your component first renders, so render again once it is, for example from <c>OnAfterRender</c>.
    /// </summary>
    [Parameter] public ElementReference? KeyboardScope { get; set; }

    /// <summary>
    /// Drives the viewer from code. Without one, the viewer uses its own, which only its toolbar reaches. Give each
    /// viewer its own controller.
    /// </summary>
    [Parameter] public PdfViewerController? Controller { get; set; }

    /// <summary>
    /// The regions to display, or null to leave them to the browser. The list is the source of truth: whenever it
    /// differs from what the viewer has, the difference goes to the browser in one call, so a change of one region in a
    /// thousand sends one region. Handle <see cref="OnRegionsChanged"/> and apply the user's changes to your list, or
    /// the next render undoes them. Apply them before the handler first awaits, because awaiting renders.
    /// </summary>
    [Parameter] public IReadOnlyCollection<PdfRegion>? Regions { get; set; }

    /// <summary>
    /// The region to select, or null for none. The viewer selects it when this value changes, after it has applied
    /// <see cref="Regions"/>, so one render can add a region and select it. An ID the viewer has no region for
    /// selects nothing, and a bound value becomes null. Bind it with <c>@bind-SelectedRegionId</c> so that it follows
    /// the user's selections too. Without the binding, the value stays the same when the user selects another
    /// region, and setting it to that same value again doesn't reselect its region. A newly opened document starts
    /// with this region selected.
    /// </summary>
    [Parameter] public string? SelectedRegionId { get; set; }

    /// <summary>
    /// Raised whenever the selection changes, with the ID of the region selected last, or null when none is.
    /// </summary>
    [Parameter] public EventCallback<string?> SelectedRegionIdChanged { get; set; }

    /// <summary>Raised when the document has opened, which can be before its first page has painted.</summary>
    [Parameter] public EventCallback<DocumentLoadedArgs> OnDocumentLoaded { get; set; }

    /// <summary>
    /// Raised when the current page changes, with its number, whether a page turn or scrolling changed it.
    /// </summary>
    [Parameter] public EventCallback<int> OnPageChanged { get; set; }

    /// <summary>Raised when the document can't open, or a page can't load or paint.</summary>
    [Parameter] public EventCallback<PdfError> OnError { get; set; }

    /// <summary>
    /// Raised when the user draws, moves, resizes or deletes regions, once the gesture has finished and never during a
    /// drag. Changes your own code makes through <see cref="Regions"/> aren't reported, and neither is a drawn region
    /// that <see cref="OnRegionDrawn"/> decides on, unless <see cref="PdfViewerController.CommitDraftAsync"/> keeps
    /// it. The user's changes cross the circuit only while this has a handler or <see cref="Regions"/> is set.
    /// </summary>
    [Parameter] public EventCallback<RegionsChangedArgs> OnRegionsChanged { get; set; }

    /// <summary>
    /// Raised when the user finishes drawing a region, so your handler can decide whether to keep it. While the
    /// handler runs, the region is a draft: it stays visible, but it can't be selected and isn't in the viewer's
    /// regions. To keep it, add a region with its ID to <see cref="Regions"/>, or call
    /// <see cref="PdfViewerController.CommitDraftAsync"/>. A draft the handler hasn't kept by the time it finishes is
    /// discarded, so rejecting one takes no code. The handler can wait as long as it needs, for example on a dialog,
    /// and the viewer stays usable meanwhile. If the document closes or the viewer is disposed during that wait, the
    /// draft is discarded and <see cref="RegionDrawnArgs.CancellationToken"/> is canceled. Without a handler, a drawn
    /// region is added at once and reported through <see cref="OnRegionsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<RegionDrawnArgs> OnRegionDrawn { get; set; }

    /// <summary>
    /// Raised when the user presses Delete on a region that isn't locked, so your handler can decide whether it
    /// goes. While this has a handler, the viewer removes nothing itself, and removing the region from
    /// <see cref="Regions"/> is the only way to delete it, so handle this only when <see cref="Regions"/> is set.
    /// Without a handler, the region is removed at once and reported through <see cref="OnRegionsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<DeleteRequestedArgs> OnDeleteRequested { get; set; }

    /// <summary>
    /// Raised when the selection changes, whoever changed it. Changes cross the circuit only while this or
    /// <see cref="SelectedRegionIdChanged"/> has a handler.
    /// </summary>
    [Parameter] public EventCallback<SelectionChangedArgs> OnSelectionChanged { get; set; }

    /// <summary>
    /// Raised when a search started with <see cref="PdfViewerController.SearchAsync"/> has found its matches, after each
    /// move to the next or previous match, even when there's one match or none, and when the search ends, which a new
    /// document also does. An ended search's result has an empty <see cref="PdfSearchResult.Query"/>.
    /// </summary>
    [Parameter] public EventCallback<PdfSearchResult> OnSearchChanged { get; set; }

    /// <summary>
    /// A label this viewer is counted under, such as <c>"statement-viewer"</c>, through the <c>Trailblazor</c> meter:
    /// in <c>trailblazor.control.shown</c> when it first renders, and in <c>trailblazor.control.used</c> for each
    /// document it opens (<c>open</c>), each page change (<c>page</c>), each zoom from its toolbar or with Ctrl and the
    /// wheel (<c>zoom</c>), and each region the user draws (<c>draw</c>), moves (<c>move</c>), resizes
    /// (<c>resize</c>) or deletes (<c>delete</c>). Each document's load is timed in <c>trailblazor.load.duration</c> and runs in a
    /// <c>TbPdfViewer load</c> span from the <c>Trailblazor</c> source, and a document that can't open is counted in
    /// <c>trailblazor.control.failed</c>, with its <see cref="PdfErrorCode"/> as <c>error.type</c>, such as
    /// <c>network</c>. Nothing in a document, and no URL, is recorded.
    /// </summary>
    [Parameter] public string? TelemetryName { get; set; }

    /// <summary>The words it shows and says, in place of the app's text for the <see cref="TbStrings"/> keys.
    /// </summary>
    [Parameter] public PdfViewerLabels Labels { get; set; } = new();

    /// <summary>Attributes for the viewer's outer element, such as <c>style</c> to give it a height.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    // The viewer can render without AddTrailblazor, and then shows its English text.
    private ITbLocalizer? Localizer => field ??= Services.GetService<ITbLocalizer>();

    private ViewerLabelTexts ScriptLabels => new(Text(Labels.Viewer, TbStrings.PdfViewerLabel),
        Text(Labels.PageOf, TbStrings.PdfViewerPageOf), Text(Labels.Regions, TbStrings.PdfViewerRegions),
        Text(Labels.Region, TbStrings.PdfViewerRegion), Text(Labels.RegionMoved, TbStrings.PdfViewerRegionMoved),
        Text(Labels.RegionResized, TbStrings.PdfViewerRegionResized),
        Text(Labels.SearchResult, TbStrings.PdfViewerSearchResult), Text(Labels.NoMatches, TbStrings.PdfViewerNoMatches));

    private string Text(string? label, string key) => label ?? Localizer?[key] ?? TbStrings.English(key);

    private string PageOf(int page, int pageCount) =>
        string.Format(CultureInfo.CurrentCulture, Text(Labels.PageOf, TbStrings.PdfViewerPageOf), page, pageCount);

    private PdfViewerController ActiveController => Controller ?? _ownController;

    private PdfViewerOptions CurrentOptions => Options ?? DefaultOptions;

    /// <summary>
    /// With <see cref="Regions"/> set, the user's changes are needed even without a handler, to know what the browser
    /// has, and with a <see cref="TelemetryName"/>, to count them.
    /// </summary>
    private ViewerSubscriptions CurrentSubscriptions =>
        new(OnRegionsChanged.HasDelegate || Regions is not null || TelemetryName is not null,
            OnSelectionChanged.HasDelegate || SelectedRegionIdChanged.HasDelegate, OnRegionDrawn.HasDelegate,
            OnDeleteRequested.HasDelegate, TelemetryName is not null);

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (CurrentOptions.KeyboardMoveModifier == CurrentOptions.KeyboardLargeStepModifier)
        {
            throw new ArgumentException(
                $"{nameof(PdfViewerOptions.KeyboardMoveModifier)} and " +
                $"{nameof(PdfViewerOptions.KeyboardLargeStepModifier)} must be different keys, but both are " +
                $"{CurrentOptions.KeyboardMoveModifier}.", nameof(Options));
        }
        if (Source?.OpenStream is not null && Services.GetService<PdfStreamRegistry>() is null)
        {
            throw new InvalidOperationException(
                $"{nameof(PdfSource)}.{nameof(PdfSource.FromStream)} needs the viewer's stream endpoint on the " +
                "server: call AddPdfViewerStreams() on the services and MapPdfViewerStreams() on the app, from " +
                "Trailblazor.PdfViewer.Server. A viewer that runs in the browser can't open a stream source, so give " +
                $"it {nameof(PdfSource)}.{nameof(PdfSource.FromUrl)} instead.");
        }
        // Until the first render has attached, there's nothing to update, and attaching sends the latest parameters.
        if (_backend is null)
        {
            return;
        }
        var previous = _attachedController;
        if (previous is null || previous == ActiveController)
        {
            await SendChangesAsync(_backend);
            return;
        }
        // The new controller takes the state at once, because detaching resets the old one's. As on the first render,
        // its waiting commands run only after any new source has started opening, so they apply to that document.
        var next = _attachedController = ActiveController;
        next.SetState(previous.PageCount, previous.CurrentPage);
        next.SetSearchResult(previous.SearchResult);
        previous.Detach(this);
        await SendChangesAsync(_backend);
        // If the viewer was disposed or swapped controllers again during the wait, this controller never takes over
        // and gives up the state it was handed.
        if (_disposed || _attachedController != next)
        {
            next.SetState(0, 0);
            next.SetSearchResult(null);
            return;
        }
        next.Attach(this, _backend);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (!firstRender)
        {
            return;
        }
        var factory = Services.GetService<IViewerBackendFactory>() ?? new JsViewerBackendFactory(JS);
        _sentOptions = CurrentOptions;
        _sentSubscriptions = CurrentSubscriptions;
        // Attaching releases what it set up itself if the viewer is disposed meanwhile, and then returns null.
        var backend = await factory.AttachAsync(_host, new ViewerNotifications(this), _sentOptions,
            _sentSubscriptions, _disposing.Token);
        if (backend is null)
        {
            return;
        }
        _backend = backend;
        // Parameters can change while attaching, so anything that changed since goes now. The source opens before the
        // controller's waiting commands run, so they apply to the document being opened.
        await SendChangesAsync(backend);
        if (!_disposed)
        {
            _attachedController = ActiveController;
            _attachedController.Attach(this, backend);
        }
    }

    /// <summary>Runs work on this viewer's renderer, as a notification from the browser does.</summary>
    internal Task DispatchAsync(Func<Task> work) => InvokeAsync(work);

    private Task SendChangesAsync(IViewerBackend backend) => _sendingChanges = SendChangesCoreAsync(backend);

    /// <summary>Sends whatever changed since it was last sent, stopping if the viewer is disposed meanwhile.</summary>
    private async Task SendChangesCoreAsync(IViewerBackend backend)
    {
        NoteSelectionRequest();
        if (!_disposed && ScriptLabels is var labels && labels != _sentLabels)
        {
            _sentLabels = labels;
            await backend.SetLabelsAsync(labels);
        }
        if (!_disposed && CurrentOptions != _sentOptions)
        {
            _sentOptions = CurrentOptions;
            await backend.ConfigureAsync(_sentOptions);
        }
        if (!_disposed && CurrentSubscriptions != _sentSubscriptions)
        {
            _sentSubscriptions = CurrentSubscriptions;
            await backend.SubscribeAsync(_sentSubscriptions);
        }
        if (!_disposed && Layout != _sentLayout)
        {
            _sentLayout = Layout;
            await backend.SetLayoutAsync(_sentLayout);
        }
        if (!_disposed && ReadOnly != _sentReadOnly)
        {
            _sentReadOnly = ReadOnly;
            await backend.SetReadOnlyAsync(_sentReadOnly);
        }
        // An element reference that hasn't been captured yet has no ID, and stands for no element.
        var scope = string.IsNullOrEmpty(KeyboardScope?.Id) ? null : KeyboardScope;
        if (!_disposed && scope?.Id != _sentKeyboardScopeId)
        {
            _sentKeyboardScopeId = scope?.Id;
            await backend.SetKeyboardScopeAsync(scope);
        }
        if (!_disposed && (Source is null ? _openedSource is not null : !Source.Equals(_openedSource)))
        {
            _openedSource = Source;
            // Opening or closing ends the document on display at once, so there's nothing to wait for. It also clears
            // the browser's regions and selection, so whatever the list holds is sent again for the next document, and
            // so is the selected region.
            ActiveController.SetState(0, 0);
            ActiveController.SetSearchResult(null);
            _knownRegions = [];
            _requestedSelectedId = null;
            _knownSelectedId = null;
            NoteSelectionRequest();
            _awaitingDocument = true;
            _draftsDiscarded.Cancel();
            _draftsDiscarded = new();
            StopServingStream();
            _load?.Finish("canceled");
            _load = null;
            if (Source is null)
            {
                await backend.CloseAsync();
            }
            else
            {
                Telemetry.Used(TelemetryName, "open");
                StartLoad();
                await backend.OpenAsync(Serve(Source), InitialPage);
            }
        }
        if (!_disposed && Regions is not null && TakeRegionChanges(Regions) is { } batch)
        {
            await backend.ApplyRegionsAsync(batch);
        }
        if (!_disposed && _selectionWaiting)
        {
            _selectionWaiting = false;
            var id = _knownSelectedId = _selectionToSend;
            var present = await backend.SelectRegionIfPresentAsync(id);
            // Nothing got selected, and the browser reports that only if something was selected before, so it's
            // raised here unless the browser has reported a newer selection meanwhile.
            if (!present && !_disposed && _knownSelectedId == id)
            {
                _knownSelectedId = null;
                await SelectedRegionIdChanged.InvokeAsync(null);
            }
        }
    }

    /// <summary>A stream source is served from the app's endpoint, and the browser fetches it from there.</summary>
    private PdfSource Serve(PdfSource source)
    {
        if (source.OpenStream is not { } openStream)
        {
            return source;
        }
        _servedStream = Services.GetRequiredService<PdfStreamRegistry>().Add(openStream);
        return source.ServedFrom(Navigation.ToAbsoluteUri(PdfStreamRegistry.Path + _servedStream).AbsoluteUri);
    }

    private void StopServingStream()
    {
        if (_servedStream is not null)
        {
            Services.GetRequiredService<PdfStreamRegistry>().Remove(_servedStream);
            _servedStream = null;
        }
    }

    private void StartLoad()
    {
        var current = Activity.Current;
        _load = Telemetry.StartCall(TelemetryName, "load");
        // The load's span lasts until the browser reports back, so the work after this isn't part of it.
        Activity.Current = current;
    }

    internal void HandleWheelZoom() => Telemetry.Used(TelemetryName, "zoom");

    private Task CountZoom(Task zooming)
    {
        Telemetry.Used(TelemetryName, "zoom");
        return zooming;
    }

    /// <summary>
    /// Notes a new value of <see cref="SelectedRegionId"/> as a selection to send, before anything is awaited.
    /// </summary>
    private void NoteSelectionRequest()
    {
        if (SelectedRegionId == _requestedSelectedId)
        {
            return;
        }
        _requestedSelectedId = SelectedRegionId;
        // A bound value that has just caught up with the browser's selection is what the browser already has.
        // Sending it back would reduce a selection of several regions to that one.
        if (SelectedRegionId != _knownSelectedId)
        {
            _selectionToSend = SelectedRegionId;
            _selectionWaiting = true;
            _reportedWhileWaiting = false;
        }
        else if (!_reportedWhileWaiting)
        {
            // There was no report to follow, so the application itself went back to what is already selected.
            _selectionWaiting = false;
        }
    }

    /// <summary>
    /// Works out what the browser needs so that its regions match the list, and counts it as sent. Returns null when
    /// nothing differs.
    /// </summary>
    private RegionBatch? TakeRegionChanges(IReadOnlyCollection<PdfRegion> regions)
    {
        var wanted = new Dictionary<string, PdfRegion>(regions.Count);
        foreach (var region in regions)
        {
            if (!wanted.TryAdd(region.Id, region))
            {
                throw new InvalidOperationException(
                    $"The Regions list has more than one region with the ID \"{region.Id}\".");
            }
        }
        var upsert = wanted.Values
            .Where(wantedRegion => !wantedRegion.Equals(_knownRegions.GetValueOrDefault(wantedRegion.Id)))
            .ToList();
        var remove = _knownRegions.Keys.Where(id => !wanted.ContainsKey(id)).ToList();
        _knownRegions = wanted;
        return upsert.Count == 0 && remove.Count == 0 ? null : new RegionBatch(upsert, remove, _lastSequence);
    }

    internal Task HandleChangesAsync(ChangesNotification notification)
    {
        _lastSequence = notification.Sequence;
        var regionsHandled = Task.CompletedTask;
        if (notification.Regions is { } changes && !_awaitingDocument)
        {
            // Recorded before the handler runs, so when it writes the user's changes into its own list, the list
            // matches what the browser has and nothing is sent back.
            foreach (var region in changes.Added.Concat(changes.Updated.Select(update => update.Region)))
            {
                _knownRegions[region.Id] = region;
            }
            foreach (var region in changes.Removed)
            {
                _knownRegions.Remove(region.Id);
            }
            CountUses(changes);
            regionsHandled = RaiseAsync(OnRegionsChanged,
                new RegionsChangedArgs(notification.Sequence, changes.Added, changes.Updated, changes.Removed));
        }
        // Raised without waiting for the regions handler, which may wait on the user for a long time. Otherwise this
        // selection would be held back and arrive after newer ones.
        var selectionHandled = Task.CompletedTask;
        if (notification.Selection is var (origin, primaryId, count))
        {
            _knownSelectedId = primaryId;
            _reportedWhileWaiting = true;
            selectionHandled = Task.WhenAll(RaiseAsync(SelectedRegionIdChanged, primaryId), RaiseAsync(
                OnSelectionChanged, new SelectionChangedArgs(notification.Sequence, origin, primaryId, count)));
        }
        return Task.WhenAll(regionsHandled, selectionHandled);
    }

    /// <summary>
    /// A drawing or a Delete that a handler decides on is counted as it reaches the handler, so not again here.
    /// </summary>
    private void CountUses(RegionChanges changes)
    {
        if (!_sentSubscriptions.Drawn)
        {
            foreach (var _ in changes.Added)
            {
                Telemetry.Used(TelemetryName, "draw");
            }
        }
        foreach (var update in changes.Updated)
        {
            if (update.Gesture is { } gesture)
            {
                Telemetry.Used(TelemetryName, gesture == EditGesture.Resize ? "resize" : "move");
            }
        }
        if (!_sentSubscriptions.DeleteRequested)
        {
            foreach (var _ in changes.Removed)
            {
                Telemetry.Used(TelemetryName, "delete");
            }
        }
    }

    /// <summary>
    /// Raises a callback so that a handler that throws before its first await faults the returned task instead of
    /// throwing to this caller.
    /// </summary>
    private static async Task RaiseAsync<TArgs>(EventCallback<TArgs> callback, TArgs args) =>
        await callback.InvokeAsync(args);

    /// <summary>
    /// Completes once the handler has finished, which is when the browser discards the draft unless it was kept. A
    /// draft drawn on the previous document was discarded when that document closed, so the handler isn't run for it.
    /// Neither is it run for a draft reported after the viewer was disposed.
    /// </summary>
    internal async Task HandleRegionDrawnAsync(RegionDrawnNotification notification)
    {
        if (_awaitingDocument || _disposed)
        {
            return;
        }
        Telemetry.Used(TelemetryName, "draw");
        await OnRegionDrawn.InvokeAsync(new RegionDrawnArgs(notification.Region, _draftsDiscarded.Token));
        // When a button click lets the handler finish, as a dialog's does, the handler completes before the render
        // that sends its list. Yielding lets that render start, and waiting for what it sends means the kept region
        // has reached the browser before this answer does. If sending failed, the render reports that itself.
        await Task.Yield();
        await _sendingChanges.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>A request made on the previous document, or after the viewer was disposed, isn't passed on.</summary>
    internal Task HandleDeleteRequestedAsync(DeleteRequestedArgs args)
    {
        if (_awaitingDocument || _disposed)
        {
            return Task.CompletedTask;
        }
        Telemetry.Used(TelemetryName, "delete");
        return OnDeleteRequested.InvokeAsync(args);
    }

    internal async Task HandleDocumentLoadedAsync(DocumentLoadedNotification notification)
    {
        _awaitingDocument = false;
        _load?.Finish("succeeded");
        _load = null;
        if (notification.LoadedWholeSize is { } size)
        {
            WarnLoadedWhole(size);
        }
        ActiveController.SetState(notification.PageCount, notification.Page);
        await OnDocumentLoaded.InvokeAsync(new DocumentLoadedArgs(notification.PageCount));
        StateHasChanged();
    }

    internal async Task HandlePageChangedAsync(PageChangedArgs args)
    {
        // A new document reports the page it opens on, which isn't a change of page.
        if (args.Page != ActiveController.CurrentPage)
        {
            Telemetry.Used(TelemetryName, "page");
        }
        ActiveController.SetState(ActiveController.PageCount, args.Page);
        await OnPageChanged.InvokeAsync(args.Page);
        StateHasChanged();
    }

    internal async Task HandleSearchChangedAsync(PdfSearchResult result)
    {
        ActiveController.SetSearchResult(result);
        await OnSearchChanged.InvokeAsync(result);
        StateHasChanged();
    }

    internal async Task HandleErrorAsync(PdfError error)
    {
        if (error.DocumentClosed)
        {
            ActiveController.SetState(0, 0);
            var code = JsonSerializer.Serialize(error.Code).Trim('"');
            _load?.FailedWithCode(code);
            _load = null;
            Telemetry.FailedWithCode(TelemetryName, "load", code);
        }
        await OnError.InvokeAsync(error);
        StateHasChanged();
    }

    /// <summary>
    /// The browser loaded the whole of a large document because the server didn't offer range requests, which only the
    /// developer can fix.
    /// </summary>
    private void WarnLoadedWhole(long size)
    {
        var logger = Services.GetService<ILogger<TbPdfViewer>>();
        if (_openedSource?.OpenStream is not null)
        {
            logger?.StreamLoadedWhole(size);
        }
        else if (_openedSource is not null)
        {
            logger?.UrlLoadedWhole(_openedSource.LogName, size);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _disposing.Cancel();
        _draftsDiscarded.Cancel();
        StopServingStream();
        _load?.Finish("canceled");
        _load = null;
        _attachedController?.Detach(this);
        if (_backend is not null)
        {
            await _backend.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }
}

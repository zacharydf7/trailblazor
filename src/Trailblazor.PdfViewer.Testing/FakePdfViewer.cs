using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.PdfViewer.Testing;

/// <summary>
/// A command the application sent through <see cref="PdfViewerController"/>. <see cref="Name"/> is the controller
/// method's name, such as <c>nameof(PdfViewerController.SetZoomAsync)</c>.
/// </summary>
public sealed record FakePdfCommand(string Name, IReadOnlyList<object?> Arguments);

/// <summary>
/// A page the viewer has an element for, a group whose accessible <see cref="Name"/> gives its place in the document,
/// such as "Page 3 of 12". A mounted page has its canvas, text and regions in the DOM; one that isn't is a placeholder.
/// </summary>
public sealed record FakePdfPage(int Number, string Name, bool IsMounted);

/// <summary>
/// Stands in for the browser side of one <see cref="TbPdfViewer"/> in a component test, such as one written with bUnit.
/// It keeps the viewer's regions, drafts, selection, tool and read-only state in memory and applies the same rules as
/// the real viewer, so the component raises the same events, in the same order and with the same sequence numbers.
/// </summary>
/// <remarks>
/// A document doesn't open by itself: after the component sends a source, call <see cref="LoadDocumentAsync"/> or
/// <see cref="FailDocumentAsync"/>. The <c>Simulate</c> methods act as the user does and complete once the component
/// has handled what they caused, including any handler that waits, such as on a dialog. They throw when the user
/// couldn't do what they ask, such as moving a locked region or drawing while the viewer is read-only, so a test can't
/// pass on something that can't happen. As in the browser, commands that name a region the viewer doesn't have, or
/// that the viewer refuses, fail with a <see cref="JSException"/>, and commands that need a document wait for one that
/// is opening. In the continuous layout, the fake counts the current page and the pages on either side of it as
/// mounted, as the browser mounts the pages near the view, and a region the user acts on has to be on one of them.
/// Searches match <see cref="PageText"/> as the browser matches a page's text, and moving to a match on a page that
/// isn't mounted makes that page current.
/// </remarks>
public sealed partial class FakePdfViewer : IViewerBackend
{
    private const double MinimumDrawSize = 2;
    private const double MinimumEditSize = 1;
    private static readonly PdfSearchResult NoSearch = new("", 0, 0, null);

    private readonly ViewerNotifications _notifications;
    private readonly OrderedDictionary<string, PdfRegion> _regions = [];
    private readonly OrderedDictionary<string, PdfRegion> _drafts = [];
    /// <summary>The drafts whose <see cref="TbPdfViewer.OnRegionDrawn"/> handler is still running.</summary>
    private readonly HashSet<string> _heldDrafts = [];
    /// <summary>The sequence of the user's latest change to each region, for batches based on an older one.</summary>
    private readonly Dictionary<string, long> _userChanges = [];
    private readonly List<FakePdfCommand> _commands = [];
    private List<string> _selected = [];
    private ViewerSubscriptions _subscriptions;
    private long _sequence;
    /// <summary>
    /// The change waiting to go to the component, which gets one notification per user action or command.
    /// </summary>
    private ChangesNotification? _pending;
    /// <summary>Like the browser's, this starts at 1 and outlives documents.</summary>
    private int _pageNumber = 1;
    private int _openingPage;
    private int? _requestedPage;
    private string _searchQuery = "";
    /// <summary>The page of each of the search's matches, in document order.</summary>
    private List<int> _matchPages = [];
    private int _matchIndex = -1;
    /// <summary>Completes when the document being opened has loaded, failed or been replaced.</summary>
    private TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _opening;
    // The zoom as the browser keeps it: a fit mode, or the number in _zoom when there's no mode.
    private PdfZoomMode? _zoomMode;
    private double _zoom = 1;
    private string? _reportedZoom;
    /// <summary>
    /// Notifications sent after the call that caused them returned, which may not have been handled yet.
    /// </summary>
    private Task _sent = Task.CompletedTask;

    internal FakePdfViewer(ViewerNotifications notifications, PdfViewerOptions options,
        ViewerSubscriptions subscriptions)
    {
        _notifications = notifications;
        Options = options;
        _subscriptions = subscriptions;
        _zoomMode = options.InitialZoom;
    }

    public PdfViewerOptions Options { get; private set; }

    /// <summary>The source the component asked for, or null when it closed the document or never set one.</summary>
    public PdfSource? Source { get; private set; }

    /// <summary>
    /// Whether the component has sent a source that <see cref="LoadDocumentAsync"/> or
    /// <see cref="FailDocumentAsync"/> hasn't answered yet.
    /// </summary>
    public bool IsOpening => _opening;

    public bool IsDocumentOpen => PageCount > 0;

    /// <summary>The open document's number of pages, or 0 when none is open.</summary>
    public int PageCount { get; private set; }

    /// <summary>The current page, or 0 when no document is open.</summary>
    public int CurrentPage => IsDocumentOpen ? _pageNumber : 0;

    /// <summary>The layout the component asked for.</summary>
    public PdfLayout Layout { get; private set; } = PdfLayout.Continuous;

    // Names each page as the browser does, with the viewer's label for pages.
    private string _pageLabel = TbStrings.English(TbStrings.PdfViewerPageOf);

    /// <summary>
    /// The pages the viewer has an element for: every page in the continuous layout, and only the current page in the
    /// single-page layout. Empty while no document is open.
    /// </summary>
    public IReadOnlyList<FakePdfPage> Pages => !IsDocumentOpen ? []
        : Layout == PdfLayout.SinglePage ? [PageAt(_pageNumber)]
        : [.. Enumerable.Range(1, PageCount).Select(PageAt)];

    /// <summary>
    /// The zoom a fit mode works out to, since the fake has no viewer size to fit the page to. 1 unless a test sets
    /// another. A change is reported with the next zoom or the next document that opens.
    /// </summary>
    public double FitZoom { get; set; } = 1;

    /// <summary>
    /// The outline <see cref="PdfViewerController.GetOutlineAsync"/> gives while a document is open, empty unless a test
    /// sets one.
    /// </summary>
    public IReadOnlyList<PdfOutlineItem> Outline { get; set; } = [];

    /// <summary>The size of every page, in the coordinates regions use. US Letter unless a test sets another.</summary>
    public double PageWidth { get; set; } = 612;

    /// <inheritdoc cref="PageWidth"/>
    public double PageHeight { get; set; } = 792;

    /// <summary>
    /// The bytes <see cref="PdfViewerController.CopyDocumentToAsync"/> copies while a document is open.
    /// </summary>
    public byte[] DocumentBytes { get; set; } = [];

    /// <summary>
    /// The text of each page, in page order, which searches match. A page past the end of the list has no text. Join
    /// lines with a line break, as the browser joins the runs of text it extracts.
    /// </summary>
    public IReadOnlyList<string> PageText { get; set; } = [];

    /// <summary>Where the search stands, or null when there's no search.</summary>
    public PdfSearchResult? SearchResult { get; private set; }

    /// <summary>Every region, in the order added.</summary>
    public IReadOnlyList<PdfRegion> Regions => [.. _regions.Values];

    /// <summary>
    /// The regions the user has drawn that are still waiting on <see cref="TbPdfViewer.OnRegionDrawn"/>.
    /// </summary>
    public IReadOnlyList<PdfRegion> Drafts => [.. _drafts.Values];

    /// <summary>The selected regions' IDs, in the order selected.</summary>
    public IReadOnlyList<string> SelectedRegionIds => [.. _selected];

    public PdfTool Tool { get; private set; } = PdfTool.Select;

    public PdfDrawDefaults? DrawDefaults { get; private set; }

    public bool ReadOnly { get; private set; }

    /// <summary>The element the component sent as <see cref="TbPdfViewer.KeyboardScope"/>, or null for none.</summary>
    public ElementReference? KeyboardScope { get; private set; }

    /// <summary>
    /// The commands the application sent through the controller, in the order the viewer received them.
    /// </summary>
    public IReadOnlyList<FakePdfCommand> Commands => _commands;

    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Finishes opening the document the component asked for, as the browser does once it has read it, and completes
    /// when the component has handled that. It opens on the page the component asked for, or the one a page turn
    /// asked for meanwhile.
    /// </summary>
    public Task LoadDocumentAsync(int pageCount = 1) => ActAsync(async notifications =>
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageCount, 1);
        RequireOpening();
        _opening = false;
        PageCount = pageCount;
        var previousPage = _pageNumber;
        _pageNumber = Math.Clamp(_requestedPage ?? _openingPage, 1, pageCount);
        await notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(pageCount, _pageNumber));
        await ReportZoomAsync(notifications);
        if (_pageNumber != previousPage)
        {
            await notifications.NotifyPageChanged(new PageChangedArgs(_pageNumber));
        }
        _opened.TrySetResult();
    });

    /// <summary>Fails the document the component asked for, as the browser does when it can't open it.</summary>
    public Task FailDocumentAsync(PdfErrorCode code = PdfErrorCode.InvalidPdf,
        string message = "The document couldn't be opened.") => ActAsync(async notifications =>
    {
        RequireOpening();
        _opening = false;
        _opened.TrySetResult();
        await notifications.NotifyError(new PdfError(code, message, DocumentClosed: true));
    });

    /// <summary>
    /// Reports an error that leaves the open document as it is, as the browser does when a page fails to load or paint.
    /// </summary>
    public Task ReportErrorAsync(PdfErrorCode code = PdfErrorCode.Render,
        string message = "The page couldn't be painted.") => ActAsync(async notifications =>
    {
        RequireDocument();
        await notifications.NotifyError(new PdfError(code, message, DocumentClosed: false));
    });

    /// <summary>
    /// Draws a rectangle on the current page with the draw tool, and returns the new region's ID. With an
    /// <see cref="TbPdfViewer.OnRegionDrawn"/> handler, the region stays a draft until the handler finishes, and this
    /// completes after that. Unless <see cref="PdfViewerOptions.DrawOverRegions"/> is on, a draw can't start on an
    /// region, because a press there selects it. The fake checks that only for
    /// <see cref="PdfRegionHitArea.Fill"/>, because the band that catches the pointer with
    /// <see cref="PdfRegionHitArea.Border"/> depends on the zoom.
    /// </summary>
    public async Task<string> SimulateDrawAsync(PageRect rect)
    {
        string? id = null;
        await ActAsync(async notifications => id = await DrawAsync(notifications, rect));
        return id!;
    }

    private async Task<string> DrawAsync(ViewerNotifications notifications, PageRect rect)
    {
        RequireDocument();
        if (Tool != PdfTool.DrawRectangle || ReadOnly)
        {
            throw new InvalidOperationException(ReadOnly
                ? "The viewer is read-only, so the user can't draw."
                : $"The user draws with the draw tool, but the tool is {Tool}.");
        }
        if (rect.Width < MinimumDrawSize || rect.Height < MinimumDrawSize || rect.X < 0 || rect.Y < 0 ||
            rect.X + rect.Width > PageWidth || rect.Y + rect.Height > PageHeight)
        {
            throw new ArgumentException(
                $"A drawn rectangle must be at least {MinimumDrawSize} units each way and lie on the page.",
                nameof(rect));
        }
        if (!Options.DrawOverRegions && Options.RegionHitArea == PdfRegionHitArea.Fill &&
            _regions.Values.FirstOrDefault(o => CatchesPress(o, rect.X, rect.Y)) is { } pressed)
        {
            throw new InvalidOperationException(
                $"The draw starts on region \"{pressed.Id}\", which catches the press, so the user would select it " +
                "rather than draw. Start on empty page area, or turn on PdfViewerOptions.DrawOverRegions.");
        }
        var defaults = DrawDefaults;
        var drawn = new PdfRegion(Guid.NewGuid().ToString(), _pageNumber, Round(rect))
        {
            Kind = defaults?.Kind,
            Label = defaults?.Label,
            CssClass = defaults?.CssClass,
            AppData = defaults?.AppData,
            Style = defaults?.Style,
        };
        _drafts[drawn.Id] = drawn;
        if (!_subscriptions.Drawn)
        {
            CommitDraft(drawn.Id);
            await SendPendingAsync(notifications);
            return drawn.Id;
        }
        _heldDrafts.Add(drawn.Id);
        await notifications.NotifyRegionDrawn(new RegionDrawnNotification(drawn));
        // A draft still there once the handler has finished wasn't kept.
        _heldDrafts.Remove(drawn.Id);
        _drafts.Remove(drawn.Id);
        return drawn.Id;
    }

    /// <summary>
    /// Clicks a region, which selects it, or empty page area when given null, which clears the selection unless the
    /// viewer is read-only.
    /// </summary>
    public Task SimulateClickAsync(string? id) => ActAsync(async notifications =>
    {
        RequireDocument();
        if (id is null)
        {
            if (Tool != PdfTool.DrawRectangle)
            {
                RequirePointerTool();
            }
            if (!ReadOnly)
            {
                Select([], ChangeOrigin.User);
            }
        }
        else
        {
            RequireRegionPressTool();
            RequireReachable(id);
            Select([id], ChangeOrigin.User);
        }
        await SendPendingAsync(notifications);
    });

    /// <summary>
    /// Presses outside the viewer, which clears the selection while
    /// <see cref="PdfViewerOptions.ClearSelectionOnOutsidePress"/> is on and the viewer isn't read-only.
    /// </summary>
    public Task SimulatePressOutsideAsync() => ActAsync(async notifications =>
    {
        if (Options.ClearSelectionOnOutsidePress && !ReadOnly)
        {
            Select([], ChangeOrigin.User);
        }
        await SendPendingAsync(notifications);
    });

    /// <summary>
    /// Changes a region's rectangle as the user does with a gesture. <see cref="EditGesture.Move"/> drags the region,
    /// which selects it first. <see cref="EditGesture.Resize"/> drags a handle, which a region has only while it's
    /// the one region selected. <see cref="EditGesture.Nudge"/> holds the move modifier and presses arrow keys, on the
    /// focused region or in <see cref="KeyboardScope"/>. That selects the region unless it's selected already, and
    /// needs keyboard editing on. The rectangle is the one the gesture ends with: on the page, at least one unit each
    /// way, and for a move or nudge the same size as before.
    /// </summary>
    public Task SimulateEditAsync(string id, PageRect rect, EditGesture gesture) => ActAsync(async notifications =>
    {
        RequireDocument();
        if (gesture == EditGesture.Move)
        {
            RequireRegionPressTool();
        }
        else
        {
            RequirePointerTool();
        }
        var target = RequireReachable(id);
        if (target.Locked)
        {
            throw new InvalidOperationException($"Region \"{id}\" is locked, so the user can't change it.");
        }
        if (rect.Width < MinimumEditSize || rect.Height < MinimumEditSize || rect.X < 0 || rect.Y < 0 ||
            rect.X + rect.Width > PageWidth || rect.Y + rect.Height > PageHeight)
        {
            throw new ArgumentException(
                $"An edited rectangle must be at least {MinimumEditSize} unit each way and lie on the page.",
                nameof(rect));
        }
        if (gesture != EditGesture.Resize && (rect.Width, rect.Height) != (target.Rect.Width, target.Rect.Height))
        {
            throw new ArgumentException(
                $"A {gesture.ToString().ToLowerInvariant()} keeps the region's size; only a resize changes it.",
                nameof(rect));
        }
        switch (gesture)
        {
            case EditGesture.Resize when _selected is not [var only] || only != id:
                throw new InvalidOperationException(
                    $"Region \"{id}\" has resize handles only while it's the one region selected.");
            case EditGesture.Nudge when !Options.KeyboardEditing:
                throw new InvalidOperationException("Keyboard editing is off, so arrow keys don't move regions.");
            case EditGesture.Move:
            case EditGesture.Nudge when !_selected.Contains(id):
                Select([id], ChangeOrigin.User);
                await SendPendingAsync(notifications);
                break;
        }
        var edited = target with { Rect = Round(rect) };
        if (edited != target)
        {
            Commit([], [new RegionUpdate(edited, target, gesture)], [], ChangeOrigin.User);
            await SendPendingAsync(notifications);
        }
    });

    /// <summary>
    /// Drags a region by a distance in the coordinates regions use, as the locator's <c>DragRegionByAsync</c> does in
    /// the browser. It's <see cref="SimulateEditAsync"/> with <see cref="EditGesture.Move"/> and the region's rectangle
    /// shifted by that distance, stopping at the page's edges as the browser does.
    /// </summary>
    public Task SimulateDragRegionByAsync(string id, double deltaX, double deltaY)
    {
        var rect = (_regions.GetValueOrDefault(id)
            ?? throw new InvalidOperationException($"No region with ID \"{id}\" exists.")).Rect;
        var x = Math.Clamp(rect.X + deltaX, 0, Math.Max(0, PageWidth - rect.Width));
        var y = Math.Clamp(rect.Y + deltaY, 0, Math.Max(0, PageHeight - rect.Height));
        return SimulateEditAsync(id, rect with { X = x, Y = y }, EditGesture.Move);
    }

    /// <summary>
    /// Focuses a region and presses Delete, which needs keyboard editing on. Focusing selects the region only with
    /// <see cref="PdfViewerOptions.SelectOnFocus"/> on, and a locked region isn't deleted. With a
    /// <see cref="TbPdfViewer.OnDeleteRequested"/> handler, the handler decides, and this completes once it has finished.
    /// </summary>
    public Task SimulateDeleteKeyAsync(string id) => ActAsync(async notifications =>
    {
        RequireDocument();
        RequirePointerTool();
        var target = RequireReachable(id);
        if (!Options.KeyboardEditing)
        {
            throw new InvalidOperationException("Keyboard editing is off, so the Delete key doesn't delete regions.");
        }
        if (Options.SelectOnFocus)
        {
            Select([id], ChangeOrigin.User);
            await SendPendingAsync(notifications);
        }
        if (target.Locked)
        {
            return;
        }
        if (_subscriptions.DeleteRequested)
        {
            await notifications.NotifyDeleteRequested(new DeleteRequestedArgs(target));
        }
        else
        {
            Commit([], [], [target], ChangeOrigin.User);
            await SendPendingAsync(notifications);
        }
    });

    /// <summary>
    /// Reports a zoom with Ctrl and the wheel or a pinch, as the browser does once the wheel rests or a pinch that
    /// zoomed ends. It only tells the component, which counts it under a <c>TelemetryName</c>, and leaves the fake's
    /// zoom as it is. Throws while <see cref="PdfViewerOptions.WheelZoom"/> is off, since neither the wheel nor a pinch
    /// zooms then.
    /// </summary>
    public Task SimulateWheelZoomAsync() => ActAsync(notifications =>
    {
        RequireDocument();
        if (!Options.WheelZoom)
        {
            throw new InvalidOperationException("Wheel zoom is off, so Ctrl and the wheel don't zoom.");
        }
        return _subscriptions.WheelZoom ? notifications.NotifyWheelZoom() : Task.CompletedTask;
    });

    /// <summary>
    /// Asks for the opening document's password, as the browser does for a protected file, and completes when the
    /// component has handled that. Pass true for a password that was wrong. The component answers through
    /// <see cref="PdfViewerController.SubmitPasswordAsync"/> or <see cref="PdfViewerController.CancelPasswordAsync"/>,
    /// which <see cref="Commands"/> records. Throws when the component has no prompt and no
    /// <c>OnPasswordRequired</c> handler, since the browser then fails such a document without asking; simulate that
    /// with <see cref="FailDocumentAsync"/> instead.
    /// </summary>
    public Task SimulatePasswordRequiredAsync(bool incorrect = false) => ActAsync(async notifications =>
    {
        RequireOpening();
        if (!_subscriptions.Password)
        {
            throw new InvalidOperationException("The component doesn't ask for passwords: it has no password prompt "
                + "and no OnPasswordRequired handler.");
        }
        await notifications.NotifyPasswordRequired(new PasswordRequiredArgs(incorrect));
    });

    /// <summary>
    /// Scrolls the continuous layout until a page is the current one, as the user does, which mounts it and the pages
    /// on either side of it. Throws in the single-page layout, where the user turns pages with the toolbar or the
    /// application's own controls instead.
    /// </summary>
    public Task SimulateScrollToPageAsync(int page) => ActAsync(async notifications =>
    {
        RequireDocument();
        if (Layout != PdfLayout.Continuous)
        {
            throw new InvalidOperationException(
                "The single-page layout doesn't scroll from page to page. Turn pages through the controller.");
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, PageCount);
        if (page != _pageNumber)
        {
            _pageNumber = page;
            await notifications.NotifyPageChanged(new PageChangedArgs(page));
        }
    });

    /// <summary>
    /// Completes once the component has handled every notification sent so far, including those that the
    /// application's own changes caused, such as a selection that a removed region ended.
    /// </summary>
    public async Task SettleAsync()
    {
        Task sent;
        do
        {
            sent = _sent;
            await sent;
        } while (sent != _sent);
    }

    // As in the browser, a new initial zoom applies at once while no document is open.
    Task IViewerBackend.ConfigureAsync(PdfViewerOptions options) => Change(() =>
    {
        if (!IsDocumentOpen && options.InitialZoom != Options.InitialZoom)
        {
            _zoomMode = options.InitialZoom;
        }
        Options = options;
    });

    Task IViewerBackend.SubscribeAsync(ViewerSubscriptions subscriptions) =>
        Change(() => _subscriptions = subscriptions);

    Task IViewerBackend.SetReadOnlyAsync(bool readOnly) => Change(() => ReadOnly = readOnly);

    Task IViewerBackend.SetLabelsAsync(ViewerLabelTexts labels) => Change(() => _pageLabel = labels.Page);

    Task IViewerBackend.SetLayoutAsync(PdfLayout layout) => Change(() => Layout = layout);

    Task IViewerBackend.SetKeyboardScopeAsync(ElementReference? scope) => Change(() => KeyboardScope = scope);

    Task IViewerBackend.OpenAsync(PdfSource source, int initialPage) => Change(() =>
    {
        CloseDocument();
        Source = source;
        if (!Options.KeepZoom)
        {
            _zoomMode = Options.InitialZoom;
        }
        _opening = true;
        _openingPage = initialPage;
        _requestedPage = null;
    });

    Task IViewerBackend.CloseAsync() => Change(() =>
    {
        CloseDocument();
        Source = null;
    });

    Task IViewerBackend.ApplyRegionsAsync(RegionBatch batch) => Change(() => Apply(batch, ChangeOrigin.Api));

    async Task<bool> IViewerBackend.SelectRegionIfPresentAsync(string? id)
    {
        var present = false;
        await Change(() =>
        {
            present = id is null || _regions.ContainsKey(id);
            Select(present && id is not null ? [id] : [], ChangeOrigin.Api);
        });
        return present;
    }

    Task IViewerBackend.GoToPageAsync(int page, CancellationToken cancellationToken) =>
        CommandAsync(nameof(PdfViewerController.GoToPageAsync), [page],
            notifications => TurnToAsync(notifications, page, cancellationToken));

    Task IViewerBackend.SetZoomAsync(double scale) => CommandAsync(nameof(PdfViewerController.SetZoomAsync), [scale],
        notifications => ZoomToAsync(notifications, null, scale));

    Task IViewerBackend.SetZoomAsync(PdfZoomMode mode) => CommandAsync(nameof(PdfViewerController.SetZoomAsync),
        [mode], notifications => ZoomToAsync(notifications, mode, _zoom));

    Task IViewerBackend.DownloadAsync(string? fileName) =>
        Record(nameof(PdfViewerController.DownloadAsync), fileName);

    Task IViewerBackend.PrintAsync(CancellationToken cancellationToken) => Record(nameof(PdfViewerController.PrintAsync));

    /// <summary>Starts only as the browser does: with the draw tool, a document open and the viewer not read-only.</summary>
    async Task<bool> IViewerBackend.StartKeyboardDrawAsync()
    {
        await Record(nameof(PdfViewerController.StartKeyboardDrawAsync));
        return IsDocumentOpen && Tool == PdfTool.DrawRectangle && !ReadOnly;
    }

    Task IViewerBackend.SubmitPasswordAsync(string password) =>
        Record(nameof(PdfViewerController.SubmitPasswordAsync), password);

    Task IViewerBackend.CancelPasswordAsync() => Record(nameof(PdfViewerController.CancelPasswordAsync));

    Task IViewerBackend.ChooseFileAsync(ElementReference input) => Record("ChooseFile");

    // As in the browser, there's nothing to multiply until a page has been sized.
    Task IViewerBackend.ZoomByAsync(double factor) => CommandAsync(nameof(PdfViewerController.ZoomByAsync), [factor],
        notifications => IsDocumentOpen ? ZoomToAsync(notifications, null, CurrentZoom * factor) : Task.CompletedTask);

    Task IViewerBackend.SetRotationAsync(int degrees) =>
        Record(nameof(PdfViewerController.SetRotationAsync), (PageRotation)degrees);

    Task IViewerBackend.RotateByAsync(int degrees) => Record(nameof(PdfViewerController.RotateByAsync), degrees);

    Task IViewerBackend.SetPageRotationAsync(int page, int? degrees) =>
        Record(nameof(PdfViewerController.SetPageRotationAsync), page, (PageRotation?)degrees);

    Task IViewerBackend.AnnounceAsync(string message) => Record(nameof(PdfViewerController.AnnounceAsync), message);

    Task IViewerBackend.ScrollRegionIntoViewAsync(string id, CancellationToken cancellationToken) =>
        CommandAsync(nameof(PdfViewerController.ScrollRegionIntoViewAsync), [id], async notifications =>
        {
            if (RequireRegion(id).Page is { } page && (_opening || !IsMounted(page)))
            {
                await TurnToAsync(notifications, page, cancellationToken);
            }
        });

    async Task<IReadOnlyList<PdfOutlineItem>> IViewerBackend.GetOutlineAsync(CancellationToken cancellationToken)
    {
        await CommandAsync(nameof(PdfViewerController.GetOutlineAsync), [], _ => WaitForDocumentAsync(cancellationToken));
        return Outline;
    }

    async Task<string> IViewerBackend.GetThumbnailUrlAsync(int page, int width, CancellationToken cancellationToken)
    {
        await CommandAsync(nameof(PdfViewerController.GetThumbnailUrlAsync), [page, width], async _ =>
        {
            await WaitForDocumentAsync(cancellationToken);
            if (page < 1 || page > PageCount)
            {
                throw new JSException($"There's no page {page}: pages run from 1 to {PageCount}.");
            }
        });
        return $"fake-thumbnail:{page}:{width}";
    }

    async Task<PageInfo> IViewerBackend.GetPageInfoAsync(int page, CancellationToken cancellationToken)
    {
        await CommandAsync(nameof(PdfViewerController.GetPageInfoAsync), [page], async _ =>
        {
            await WaitForDocumentAsync(cancellationToken);
            if (page < 1 || page > PageCount)
            {
                throw new JSException($"Page must be from 1 to {PageCount}, but was {page}.");
            }
        });
        return new PageInfo(page, null, PageWidth, PageHeight, PageRotation.None);
    }

    Task IViewerBackend.SetToolAsync(PdfTool tool, PdfDrawDefaults? drawDefaults) =>
        CommandAsync(nameof(PdfViewerController.SetToolAsync), [tool, drawDefaults], _ =>
        {
            CheckAppData(drawDefaults?.AppData);
            Tool = tool;
            DrawDefaults = drawDefaults;
            return Task.CompletedTask;
        });

    Task IViewerBackend.CopyDocumentToAsync(Stream destination, long maximumSize,
        CancellationToken cancellationToken) =>
        CommandAsync(nameof(PdfViewerController.CopyDocumentToAsync), [destination], async _ =>
        {
            await WaitForDocumentAsync(cancellationToken);
            if (DocumentBytes.Length > maximumSize)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumSize),
                    $"The document is {DocumentBytes.Length} bytes, more than the {maximumSize} allowed.");
            }
            await destination.WriteAsync(DocumentBytes, cancellationToken);
        });

    Task IViewerBackend.MoveRegionByAsync(string id, double deltaX, double deltaY) =>
        CommandAsync(nameof(PdfViewerController.MoveRegionByAsync), [id, deltaX, deltaY], async notifications =>
        {
            RequireRegion(id);
            await WaitForDocumentAsync(CancellationToken.None);
            var target = RequireRegion(id);
            if (target.Locked || target.Hidden)
            {
                return;
            }
            var rect = target.Rect;
            var x = Math.Clamp(rect.X + deltaX, 0, Math.Max(PageWidth - rect.Width, 0));
            var y = Math.Clamp(rect.Y + deltaY, 0, Math.Max(PageHeight - rect.Height, 0));
            var moved = target with { Rect = Round(rect with { X = x, Y = y }) };
            if (moved != target)
            {
                Commit([], [new RegionUpdate(moved, target, EditGesture.Nudge)], [], ChangeOrigin.User);
                await SendPendingAsync(notifications);
            }
        });

    Task IViewerBackend.CommitDraftAsync(string id) =>
        CommandAsync(nameof(PdfViewerController.CommitDraftAsync), [id], async notifications =>
        {
            CommitDraft(id);
            await SendPendingAsync(notifications);
        });

    Task IViewerBackend.DiscardDraftAsync(string id) =>
        CommandAsync(nameof(PdfViewerController.DiscardDraftAsync), [id], _ =>
        {
            _drafts.Remove(id);
            return Task.CompletedTask;
        });

    Task IViewerBackend.SelectRegionsAsync(IEnumerable<string> ids)
    {
        var list = ids.ToList();
        return CommandAsync(nameof(PdfViewerController.SelectRegionsAsync), [list], async notifications =>
        {
            Select(list, ChangeOrigin.Api);
            await SendPendingAsync(notifications);
        });
    }

    async Task<IReadOnlyList<string>> IViewerBackend.GetSelectedRegionIdsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> ids = [];
        await CommandAsync(nameof(PdfViewerController.GetSelectedRegionIdsAsync), [], _ =>
        {
            ids = SelectedRegionIds;
            return Task.CompletedTask;
        });
        return ids;
    }

    async Task<PdfSearchResult> IViewerBackend.SearchAsync(string query, PdfSearchOptions? options,
        CancellationToken cancellationToken)
    {
        var result = NoSearch;
        await CommandAsync(nameof(PdfViewerController.SearchAsync), [query, options], async notifications =>
        {
            if (SearchPattern(query, options ?? new()) is not { } pattern)
            {
                await EndSearchAsync(notifications);
                return;
            }
            await WaitForDocumentAsync(cancellationToken);
            _searchQuery = query;
            _matchPages = [.. Enumerable.Range(1, PageCount)
                .SelectMany(page => Enumerable.Repeat(page, pattern.Count(TextOf(page))))];
            var after = _matchPages.FindIndex(page => page >= _pageNumber);
            _matchIndex = _matchPages.Count == 0 ? -1 : Math.Max(after, 0);
            result = await ShowMatchAsync(notifications, cancellationToken);
        });
        return result;
    }

    Task<PdfSearchResult> IViewerBackend.NextMatchAsync(CancellationToken cancellationToken) =>
        StepAsync(nameof(PdfViewerController.NextMatchAsync), 1, cancellationToken);

    Task<PdfSearchResult> IViewerBackend.PreviousMatchAsync(CancellationToken cancellationToken) =>
        StepAsync(nameof(PdfViewerController.PreviousMatchAsync), -1, cancellationToken);

    Task IViewerBackend.ClearSearchAsync() =>
        CommandAsync(nameof(PdfViewerController.ClearSearchAsync), [], EndSearchAsync);

    /// <summary>Discards the drafts whose handlers were still running, as the browser does.</summary>
    ValueTask IAsyncDisposable.DisposeAsync()
    {
        IsDisposed = true;
        foreach (var id in _heldDrafts)
        {
            _drafts.Remove(id);
        }
        _heldDrafts.Clear();
        _pending = null;
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Applies a change the component sends. Any notification it causes goes once the call has returned, as the
    /// browser's does.
    /// </summary>
    private Task Change(Action change) => DispatchAsync(_ =>
    {
        change();
        if (TakePending() is { } pending)
        {
            Send(pending);
        }
        return Task.CompletedTask;
    });

    private double CurrentZoom => _zoomMode is null ? _zoom : FitZoom;

    /// <summary>Keeps a zoom, between 10% and 1000% as in the browser, and reports it while a page is shown.</summary>
    private Task ZoomToAsync(ViewerNotifications notifications, PdfZoomMode? mode, double zoom)
    {
        if (!double.IsFinite(zoom))
        {
            return Task.CompletedTask;
        }
        (_zoomMode, _zoom) = (mode, Math.Clamp(zoom, 0.1, 10));
        return IsDocumentOpen ? ReportZoomAsync(notifications) : Task.CompletedTask;
    }

    /// <summary>Reports the zoom when it changed.</summary>
    private async Task ReportZoomAsync(ViewerNotifications notifications)
    {
        var zoom = $"{CurrentZoom} {_zoomMode}";
        if (_reportedZoom == zoom)
        {
            return;
        }
        _reportedZoom = zoom;
        await notifications.NotifyZoomChanged(new ZoomChangedArgs(CurrentZoom, _zoomMode));
    }

    private Task Record(string name, params object?[] arguments) =>
        CommandAsync(name, arguments, _ => Task.CompletedTask);

    /// <summary>Records and runs a command, which completes once the component has handled what it caused.</summary>
    private Task CommandAsync(string name, object?[] arguments, Func<ViewerNotifications, Task> command) =>
        DispatchAsync(async notifications =>
        {
            ThrowIfDisposed();
            _commands.Add(new FakePdfCommand(name, arguments));
            await command(notifications);
        });

    /// <summary>
    /// Runs something the user or the browser does, and completes once the component has handled all it caused,
    /// including notifications that the application's own changes caused meanwhile.
    /// </summary>
    private Task ActAsync(Func<ViewerNotifications, Task> action) => DispatchAsync(async notifications =>
    {
        await action(notifications);
        await SettleAsync();
    });

    private Task DispatchAsync(Func<ViewerNotifications, Task> work) =>
        _notifications.DispatchAsync(async notifications =>
        {
            ThrowIfDisposed();
            await work(notifications);
        });

    private void Send(ChangesNotification pending) => SendLater(notifications => notifications.NotifyChanges(pending));

    /// <summary>
    /// Sends a notification after the current call has returned, and tracks it for <see cref="SettleAsync"/>.
    /// </summary>
    private void SendLater(Func<ViewerNotifications, Task> notify)
    {
        _sent = Task.WhenAll(_sent, SendLaterAsync());

        async Task SendLaterAsync()
        {
            await Task.Yield();
            await _notifications.DispatchAsync(notify);
        }
    }

    private async Task SendPendingAsync(ViewerNotifications notifications)
    {
        if (TakePending() is { } pending)
        {
            await notifications.NotifyChanges(pending);
        }
    }

    private ChangesNotification? TakePending()
    {
        var pending = _pending;
        _pending = null;
        return pending;
    }

    /// <summary>The notification that will carry this change, so changes made together arrive together.</summary>
    private ChangesNotification Pending(long sequence) =>
        _pending = (_pending ?? new ChangesNotification(sequence, null, null)) with { Sequence = sequence };

    /// <summary>
    /// Applies a batch as the browser's store does, leaving alone regions the user changed after the sequence the batch
    /// is based on.
    /// </summary>
    private void Apply(RegionBatch batch, ChangeOrigin origin)
    {
        var ids = batch.Upsert.Select(region => region.Id).ToHashSet();
        if (ids.Count != batch.Upsert.Count)
        {
            throw new JSException("Region IDs must be unique.");
        }
        if (batch.Remove.FirstOrDefault(ids.Contains) is { } both)
        {
            throw new JSException($"Region \"{both}\" can't be both upserted and removed.");
        }
        foreach (var region in batch.Upsert)
        {
            CheckAppData(region.AppData);
        }
        bool ChangedSince(string id) => _userChanges.GetValueOrDefault(id) > batch.BasedOn;

        var added = new List<PdfRegion>();
        var updated = new List<RegionUpdate>();
        foreach (var incoming in batch.Upsert.Where(region => !ChangedSince(region.Id)))
        {
            if (!_regions.TryGetValue(incoming.Id, out var previous))
            {
                added.Add(incoming);
            }
            else if (previous != incoming)
            {
                updated.Add(new RegionUpdate(incoming, previous));
            }
        }
        var removed = batch.Remove.Distinct().Where(id => !ChangedSince(id))
            .Select(id => _regions.GetValueOrDefault(id)).OfType<PdfRegion>().ToList();
        foreach (var (id, changed) in _userChanges.ToList())
        {
            if (changed <= batch.BasedOn)
            {
                _userChanges.Remove(id);
            }
        }
        Commit(added, updated, removed, origin);
    }

    /// <summary>
    /// Stores a change and reports it once. Removed regions leave the selection first, as a change of its own, and
    /// drafts the change committed are resolved after it.
    /// </summary>
    private void Commit(IReadOnlyList<PdfRegion> added, IReadOnlyList<RegionUpdate> updated,
        IReadOnlyList<PdfRegion> removed, ChangeOrigin origin)
    {
        if (added.Count + updated.Count + removed.Count == 0)
        {
            return;
        }
        var gone = removed.Select(region => region.Id).ToHashSet();
        if (_selected.Any(gone.Contains))
        {
            Select([.. _selected.Where(id => !gone.Contains(id))], origin);
        }
        var committed = added.Where(region => _drafts.Remove(region.Id)).ToList();
        var sequence = ++_sequence;
        foreach (var region in removed)
        {
            _regions.Remove(region.Id);
        }
        foreach (var region in added.Concat(updated.Select(update => update.Region)))
        {
            _regions[region.Id] = region;
        }
        if (origin == ChangeOrigin.User)
        {
            foreach (var id in gone.Concat(added.Concat(updated.Select(update => update.Region)).Select(o => o.Id)))
            {
                _userChanges[id] = sequence;
            }
            if (_subscriptions.Regions)
            {
                var pending = Pending(sequence);
                var regions = pending.Regions ?? new RegionChanges([], [], []);
                _pending = pending with
                {
                    Regions = new RegionChanges([.. regions.Added, .. added], [.. regions.Updated, .. updated],
                        [.. regions.Removed, .. removed]),
                };
            }
        }
        foreach (var draft in committed)
        {
            // The application may have kept it hidden or unselectable, and then it isn't selected.
            if (Options.SelectOnCreate && _regions.GetValueOrDefault(draft.Id) is { Selectable: true, Hidden: false })
            {
                Select([draft.Id], ChangeOrigin.User);
            }
        }
    }

    private void CommitDraft(string id)
    {
        if (_drafts.TryGetValue(id, out var draft))
        {
            Commit([draft], [], [], ChangeOrigin.User);
        }
    }

    /// <summary>Selects exactly these regions. A repeated ID counts once, at its first position.</summary>
    private void Select(IReadOnlyList<string> ids, ChangeOrigin origin)
    {
        var selected = ids.Distinct().ToList();
        foreach (var id in selected)
        {
            RequireRegion(id);
        }
        if (selected.SequenceEqual(_selected))
        {
            return;
        }
        _selected = selected;
        var sequence = ++_sequence;
        if (_subscriptions.Selection)
        {
            _pending = Pending(sequence) with
            {
                Selection = new SelectionState(origin, selected.LastOrDefault(), selected.Count),
            };
        }
    }

    /// <summary>
    /// Removes every region and draft, and forgets which regions the user changed, as closing a document does in the
    /// browser.
    /// </summary>
    private void CloseDocument()
    {
        Commit([], [], [.. _regions.Values], ChangeOrigin.Api);
        _userChanges.Clear();
        _drafts.Clear();
        _heldDrafts.Clear();
        if (ForgetSearch())
        {
            SendLater(notifications => notifications.NotifySearchChanged(NoSearch));
        }
        PageCount = 0;
        _reportedZoom = null;
        _opening = false;
        _opened.TrySetResult();
        _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private async Task<PdfSearchResult> StepAsync(string name, int by, CancellationToken cancellationToken)
    {
        var result = NoSearch;
        await CommandAsync(name, [], async notifications =>
        {
            if (SearchResult is null)
            {
                return;
            }
            if (_matchPages.Count > 0)
            {
                _matchIndex = (_matchIndex + by + _matchPages.Count) % _matchPages.Count;
            }
            result = await ShowMatchAsync(notifications, cancellationToken);
        });
        return result;
    }

    /// <summary>Turns to the current match's page if it isn't mounted, then reports the result.</summary>
    private async Task<PdfSearchResult> ShowMatchAsync(ViewerNotifications notifications,
        CancellationToken cancellationToken)
    {
        int? page = _matchIndex < 0 ? null : _matchPages[_matchIndex];
        if (page is { } shown && !IsMounted(shown))
        {
            await TurnToAsync(notifications, shown, cancellationToken);
        }
        var result = SearchResult = new PdfSearchResult(_searchQuery, _matchIndex + 1, _matchPages.Count, page);
        await notifications.NotifySearchChanged(result);
        return result;
    }

    private async Task EndSearchAsync(ViewerNotifications notifications)
    {
        if (ForgetSearch())
        {
            await notifications.NotifySearchChanged(NoSearch);
        }
    }

    /// <summary>Ends the search, and returns whether there was one.</summary>
    private bool ForgetSearch()
    {
        var searching = SearchResult is not null;
        SearchResult = null;
        _matchPages = [];
        _matchIndex = -1;
        return searching;
    }

    /// <summary>
    /// A page's text, normalized as in the browser: each character with the marks that follow it, so a ligature such as
    /// "ﬁ" matches "fi" and "e" with a combining accent matches "é".
    /// </summary>
    private string TextOf(int page) => CharacterWithMarks().Replace(page <= PageText.Count ? PageText[page - 1] : "",
        character => character.Value.Normalize(NormalizationForm.FormKC));

    /// <summary>
    /// The pattern a query matches, as the browser builds it, or null for a query with nothing but whitespace.
    /// Whitespace in the query matches any run of whitespace, and every other character matches itself.
    /// </summary>
    private static Regex? SearchPattern(string query, PdfSearchOptions options)
    {
        var words = query.Normalize(NormalizationForm.FormKC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }
        var pattern = string.Join(@"\s+", words.Select(Regex.Escape));
        if (options.WholeWord && StartsWithWordCharacter().IsMatch(words[0]))
        {
            pattern = $@"(?<![\p{{L}}\p{{M}}\p{{N}}_]){pattern}";
        }
        if (options.WholeWord && EndsWithWordCharacter().IsMatch(words[^1]))
        {
            pattern = $@"{pattern}(?![\p{{L}}\p{{M}}\p{{N}}_])";
        }
        return new Regex(pattern, options.CaseSensitive ? RegexOptions.CultureInvariant
            : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    [GeneratedRegex(@"(?:[\uD800-\uDBFF][\uDC00-\uDFFF]|\P{M})\p{M}*|\p{M}+")]
    private static partial Regex CharacterWithMarks();

    [GeneratedRegex(@"^[\p{L}\p{M}\p{N}_]")]
    private static partial Regex StartsWithWordCharacter();

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}_]$")]
    private static partial Regex EndsWithWordCharacter();

    /// <summary>Rounds to whole units, keeping the rectangle on the page, when the options ask for it.</summary>
    private PageRect Round(PageRect rect)
    {
        if (!Options.RoundCoordinates)
        {
            return rect;
        }
        var x = Math.Clamp(JsRound(rect.X), 0, PageWidth);
        var y = Math.Clamp(JsRound(rect.Y), 0, PageHeight);
        var right = Math.Min(JsRound(rect.X + rect.Width), Math.Floor(PageWidth));
        var bottom = Math.Min(JsRound(rect.Y + rect.Height), Math.Floor(PageHeight));
        return new PageRect(x, y, Math.Max(right - x, 0), Math.Max(bottom - y, 0));
    }

    /// <summary>JavaScript's Math.round, which rounds halves up rather than to even.</summary>
    private static double JsRound(double value) => Math.Floor(value + 0.5);

    private static void CheckAppData(IReadOnlyDictionary<string, string>? appData)
    {
        foreach (var key in appData?.Keys ?? [])
        {
            if (!AppDataKey().IsMatch(key))
            {
                throw new JSException($"App data key \"{key}\" must start with a lowercase letter and " +
                    "contain only lowercase letters, digits and hyphens.");
            }
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex AppDataKey();

    /// <summary>A region a command names, which fails in the browser if there's no such region.</summary>
    private PdfRegion RequireRegion(string id) => _regions.GetValueOrDefault(id)
        ?? throw new JSException($"No region with ID \"{id}\" exists.");

    /// <summary>A region the user can point at and act on, on a mounted page.</summary>
    private PdfRegion RequireReachable(string id)
    {
        var target = _regions.GetValueOrDefault(id)
            ?? throw new InvalidOperationException($"No region with ID \"{id}\" exists.");
        var reason = target switch
        {
            { Page: { } page } when !IsMounted(page) => Layout == PdfLayout.SinglePage
                ? $"is on page {page}, but page {_pageNumber} is displayed"
                : $"is on page {page}, which isn't mounted while page {_pageNumber} is current",
            { Hidden: true } => "is hidden",
            { Selectable: false } => "isn't selectable",
            { EditableWhenReadOnly: false } when ReadOnly => "isn't editable while the viewer is read-only",
            _ => null,
        };
        return reason is null
            ? target
            : throw new InvalidOperationException($"Region \"{id}\" {reason}, so the user can't reach it.");
    }

    /// <summary>
    /// A resize, a nudge, Delete and, unless the draw tool is chosen, a click on empty page area need the select tool,
    /// which read-only mode also gives.
    /// </summary>
    private void RequirePointerTool()
    {
        if (!ReadOnly && Tool != PdfTool.Select)
        {
            throw new InvalidOperationException(
                $"The user acts on regions with the select tool, but the tool is {Tool}.");
        }
    }

    /// <summary>
    /// Pressing a region needs the select tool, or the draw tool while <see cref="PdfViewerOptions.DrawOverRegions"/>
    /// is off.
    /// </summary>
    private void RequireRegionPressTool()
    {
        if (Tool != PdfTool.DrawRectangle || ReadOnly)
        {
            RequirePointerTool();
        }
        else if (Options.DrawOverRegions)
        {
            throw new InvalidOperationException(
                "The draw tool draws over regions while DrawOverRegions is on, so a press doesn't reach them.");
        }
    }

    /// <summary>
    /// Whether a page is mounted: the current page, and in the continuous layout the pages on either side of it too.
    /// </summary>
    private bool IsMounted(int page) =>
        Layout == PdfLayout.SinglePage ? page == _pageNumber : Math.Abs(page - _pageNumber) <= 1;

    private FakePdfPage PageAt(int page) =>
        new(page, string.Format(CultureInfo.InvariantCulture, _pageLabel, page, PageCount), IsMounted(page));

    /// <summary>Whether a region on the current page catches a press at a point, with the fill hit area.</summary>
    private bool CatchesPress(PdfRegion target, double x, double y) =>
        (target.Page is null || target.Page == _pageNumber) && !target.Hidden && target.Selectable &&
        x >= target.Rect.X && x < target.Rect.X + target.Rect.Width &&
        y >= target.Rect.Y && y < target.Rect.Y + target.Rect.Height;

    /// <summary>
    /// Turns to a page, or while a document is opening, makes it open on that page and waits for it, as the browser
    /// does.
    /// </summary>
    private async Task TurnToAsync(ViewerNotifications notifications, int page, CancellationToken cancellationToken)
    {
        if (_opening)
        {
            _requestedPage = page;
            await _opened.Task.WaitAsync(cancellationToken);
        }
        else if (IsDocumentOpen && Math.Clamp(page, 1, PageCount) is var shown && shown != _pageNumber)
        {
            _pageNumber = shown;
            await notifications.NotifyPageChanged(new PageChangedArgs(shown));
        }
    }

    /// <summary>Waits for a document that is opening, and fails as the browser does if none is open then.</summary>
    private async Task WaitForDocumentAsync(CancellationToken cancellationToken)
    {
        if (_opening)
        {
            await _opened.Task.WaitAsync(cancellationToken);
        }
        if (!IsDocumentOpen)
        {
            throw new JSException("No document is open.");
        }
    }

    private void RequireDocument()
    {
        if (!IsDocumentOpen)
        {
            throw new InvalidOperationException("No document is open. Set a source and call LoadDocumentAsync first.");
        }
    }

    private void RequireOpening()
    {
        if (!_opening)
        {
            throw new InvalidOperationException("No document is opening. Give the viewer a source first.");
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(IsDisposed, this);
}

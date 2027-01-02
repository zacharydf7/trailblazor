namespace Trailblazor.PdfViewer;

/// <summary>
/// Drives a <see cref="TbPdfViewer"/> from code, including from other components: create one, pass it to the viewer's
/// <see cref="TbPdfViewer.Controller"/> parameter, and share it. Commands issued before the viewer is ready, or
/// while no viewer has it, wait and then run in the order issued once a viewer takes it.
/// </summary>
public sealed class PdfViewerController
{
    private const long DefaultMaximumDocumentSize = 1024L * 1024 * 1024;

    private readonly List<Func<IViewerBackend, Task>> _waiting = [];
    private IViewerBackend? _backend;
    private object? _viewer;
    private Action? _pageRotationsChanged;
    private Action<double?, PdfZoomMode?>? _zoomSet;
    private Func<Task>? _reload;

    /// <summary>Whether a document has opened and not closed since.</summary>
    public bool IsDocumentOpen => PageCount > 0;

    /// <summary>The open document's number of pages, or 0 when none is open.</summary>
    public int PageCount { get; private set; }

    /// <summary>
    /// The current page, or 0 when no document is open. In the continuous layout, it follows the user's scrolling: it
    /// stays current while all of it is in view, and otherwise the page that takes up most of the view becomes current.
    /// Of two pages side by side, equally in view, that's the first.
    /// </summary>
    public int CurrentPage { get; private set; }

    /// <summary>
    /// Where the search stands, as the viewer last reported it, or null when there's no search. A new document ends the
    /// search.
    /// </summary>
    public PdfSearchResult? SearchResult { get; private set; }

    /// <summary>
    /// Whether the pages show dark now. With <see cref="PdfPageColors.Theme"/>, this follows the theme around the
    /// viewer, which only the browser knows. False while no viewer has this controller.
    /// </summary>
    public bool PagesAreDark { get; private set; }

    /// <summary>
    /// Whether the viewer fills the screen now. It follows the browser, so it's false again once the user presses
    /// Escape. False while no viewer has this controller.
    /// </summary>
    public bool IsFullScreen { get; private set; }

    /// <summary>
    /// Raised when <see cref="IsDocumentOpen"/>, <see cref="PageCount"/>, <see cref="CurrentPage"/>,
    /// <see cref="SearchResult"/>, <see cref="Zoom"/>, <see cref="PagesAreDark"/> or <see cref="IsFullScreen"/> changes.
    /// </summary>
    public event Action? StateChanged;

    /// <summary>
    /// Raised each time the pages change colors (to dark or back, or from one dark color to another, as when the app
    /// changes <c>--tb-pdf-dark-paper</c>), each time layers are shown or hidden, and each time the browser zooms or the
    /// window moves to a screen with a different pixel ratio. Images from <see cref="GetShownThumbnailUrlAsync"/> are out
    /// of date then, so ask for them again.
    /// </summary>
    public event Action? PagesRecolored;

    // Kept so the side panel can draw a page's thumbnail again at the rotation set for it.
    private readonly Dictionary<int, PageRotation> _pageRotations = [];

    /// <summary>
    /// Opens the document again from its <see cref="TbPdfViewer.Source"/>, or the file the user chose with the Open
    /// button, such as once the connection is back or the file has changed, and completes once the viewer has started
    /// opening it. Without this, a viewer opens a document again only when its source changes. It opens on
    /// <see cref="TbPdfViewer.InitialPage"/>; to keep the reader's page, read <see cref="CurrentPage"/> before this
    /// call, which resets it, and pass it to <see cref="GoToPageAsync"/> right after. The viewer's Retry button, shown
    /// after a document failed to open, does the same. Does nothing without a source.
    /// </summary>
    public Task ReloadAsync() => SendAsync(_ => _reload!());

    /// <summary>
    /// Completes once the page is shown, or once the turn has failed or another has replaced it. In the continuous
    /// layout, the page's top is scrolled to just below the viewer's padding (<c>--tb-pdf-viewer-padding</c>, 8px by
    /// default). While a document is opening, it opens on this page
    /// instead of <see cref="TbPdfViewer.InitialPage"/>. Failures are reported through
    /// <see cref="TbPdfViewer.OnError"/>. Canceling stops the wait, not the page turn.
    /// </summary>
    public Task GoToPageAsync(int page, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GoToPageAsync(page, cancellationToken), cancellationToken);

    /// <summary>
    /// Goes to the next page, as the toolbar's button does, and completes as <see cref="GoToPageAsync"/> does. With a
    /// <see cref="TbPdfViewer.Spread"/>, it passes over the page beside the current one while all of that page's width
    /// is in view, unless that's the document's last page. On the last page, it does nothing.
    /// </summary>
    public Task NextPageAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.TurnPageAsync(forward: true, cancellationToken), cancellationToken);

    /// <summary>
    /// Goes to the page before, as the toolbar's button does, and passes over the page beside the current one as
    /// <see cref="NextPageAsync"/> does, unless that's the first page. On the first page, it does nothing.
    /// </summary>
    public Task PreviousPageAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.TurnPageAsync(forward: false, cancellationToken), cancellationToken);

    /// <summary>Zooms to <paramref name="scale"/>, where 1 is 100%.</summary>
    public Task SetZoomAsync(double scale) => SendAsync(backend =>
    {
        _zoomSet?.Invoke(scale, null);
        return backend.SetZoomAsync(scale);
    });

    /// <summary>
    /// Zooms so the page's width fills the viewer inside its padding (<see cref="PdfZoomMode.FitWidth"/>) or the whole
    /// page fits
    /// (<see cref="PdfZoomMode.FitPage"/>), and keeps it so as the viewer resizes.
    /// </summary>
    public Task SetZoomAsync(PdfZoomMode mode) => SendAsync(backend =>
    {
        _zoomSet?.Invoke(null, mode);
        return backend.SetZoomAsync(mode);
    });

    /// <summary>
    /// The zoom the viewer shows, where 1 is 100%, or null while no page has been sized. It changes when the viewer
    /// reports a new zoom, as <see cref="TbPdfViewer.OnZoomChanged"/> does.
    /// </summary>
    public double? Zoom { get; private set; }

    /// <summary>The fit mode that worked out <see cref="Zoom"/>, or null for a zoom set as a number.</summary>
    public PdfZoomMode? ZoomMode { get; private set; }

    /// <summary>
    /// Saves the document to the user's device under <paramref name="fileName"/>, or else its own name: the URL's last
    /// segment or the chosen file's name. The browser builds the file from the bytes it has, so none cross a Blazor
    /// Server circuit.
    /// </summary>
    public Task DownloadAsync(string? fileName = null) => SendAsync(backend => backend.DownloadAsync(fileName));

    /// <summary>
    /// Prints the document through the browser's print dialog, each page as it's displayed, and completes once the
    /// dialog closes. Every page is drawn first, at up to 150 pixels per inch, so a range-loaded document fetches the
    /// parts it hasn't yet, and a long document takes a while and holds an image of each page until the dialog closes.
    /// Closing the document stops a print being prepared. Canceling stops the wait, not the print. Failures are
    /// reported through <see cref="TbPdfViewer.OnError"/>.
    /// </summary>
    public Task PrintAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.PrintAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Fills the screen with the whole viewer, toolbar and side panel included, or brings it back to the page. Call it
    /// from a click or key handler: a browser lets a page fill the screen only within a few seconds of a click or key
    /// press, so a call at another time fails. It also fails in Safari on iPhone, and in a frame whose page doesn't
    /// allow it. A failure is reported through <see cref="TbPdfViewer.OnError"/> with
    /// <see cref="PdfErrorCode.Command"/>. <see cref="IsFullScreen"/> changes once the browser has filled the screen or
    /// left it.
    /// </summary>
    public Task SetFullScreenAsync(bool on) => SendAsync(backend => backend.SetFullScreenAsync(on));

    /// <summary>
    /// Starts drawing a region from the keyboard, for users who can't drag, and completes with whether it started: only
    /// with <see cref="PdfTool.DrawRectangle"/> chosen, a document open and the viewer not read-only. A rectangle shows
    /// in the middle of the current page's visible part, with focus in the scrolling area. Arrow keys move it and
    /// Shift with them resizes it; Enter keeps it, which raises <see cref="TbPdfViewer.OnRegionDrawn"/> as drawing with
    /// the pointer does, and Escape cancels it. Unlike most commands, it doesn't wait for a document: with none open yet, it completes with false.
    /// </summary>
    public Task<bool> StartKeyboardDrawAsync() =>
        RunAsync(backend => backend.StartKeyboardDrawAsync(), CancellationToken.None);

    /// <summary>
    /// Tries a password for the document waiting for one, as <see cref="TbPdfViewer.OnPasswordRequired"/> reports. A
    /// wrong one raises that event again, with <see cref="PasswordRequiredArgs.Incorrect"/> set.
    /// </summary>
    public Task SubmitPasswordAsync(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return SendAsync(backend => backend.SubmitPasswordAsync(password));
    }

    /// <summary>
    /// Gives up the document waiting for a password, which then fails with
    /// <see cref="PdfErrorCode.PasswordRequired"/> through <see cref="TbPdfViewer.OnError"/>.
    /// </summary>
    public Task CancelPasswordAsync() => SendAsync(backend => backend.CancelPasswordAsync());

    /// <summary>
    /// Sets the viewing rotation, <see cref="PageRotation.None"/>, <see cref="PageRotation.Clockwise90"/>,
    /// <see cref="PageRotation.Rotate180"/> or <see cref="PageRotation.Clockwise270"/>, which is added to any rotation the
    /// page already has. It lasts until another document opens, unless <see cref="PdfViewerOptions.KeepRotation"/> is on.
    /// </summary>
    public Task SetRotationAsync(PageRotation rotation)
    {
        ThrowIfUndefined(rotation);
        return SendAsync(backend => backend.SetRotationAsync((int)rotation));
    }

    /// <summary>
    /// Sets the rotation one page ends up with, replacing both its own rotation and the viewing rotation. Pass null to
    /// return to its own rotation plus the viewing rotation. The result doesn't depend on any rotation the page already
    /// has.
    /// </summary>
    public async Task SetPageRotationAsync(int page, PageRotation? rotation)
    {
        if (rotation is { } value)
        {
            ThrowIfUndefined(value);
            _pageRotations[page] = value;
        }
        else
        {
            _pageRotations.Remove(page);
        }
        await SendAsync(backend => backend.SetPageRotationAsync(page, (int?)rotation));
        // Tell the viewer only after the script has the rotation, so a redrawn thumbnail uses it.
        _pageRotationsChanged?.Invoke();
    }

    /// <summary>
    /// Turns to a region's page if it isn't mounted, or isn't the current one in the single-page layout, then scrolls
    /// only as far as it takes to show the region. Completes once it's in view. Canceling stops the wait, not the
    /// scrolling.
    /// </summary>
    public Task ScrollRegionIntoViewAsync(string id, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.ScrollRegionIntoViewAsync(id, cancellationToken), cancellationToken);

    /// <summary>
    /// Announces a message to screen reader users through the viewer's polite ARIA live region, which also reports moves
    /// and resizes made with the keyboard. Use it for a change your application makes that those users can't otherwise
    /// perceive, such as an undo. A message that repeats the current one is cleared and set again on the next frame, so
    /// screen readers speak it again.
    /// </summary>
    public Task AnnounceAsync(string message) => SendAsync(backend => backend.AnnounceAsync(message));

    /// <summary>
    /// A page's label, and its size and rotation in the coordinates regions use, whether or not it's mounted.
    /// </summary>
    public Task<PageInfo> GetPageInfoAsync(int page, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetPageInfoAsync(page, cancellationToken), cancellationToken);

    /// <summary>
    /// The open document's outline, its table of contents, which is empty if the document has none. It waits for a
    /// document being opened, and the task fails, rather than reporting through <see cref="TbPdfViewer.OnError"/>, if the
    /// outline can't be read.
    /// </summary>
    public Task<IReadOnlyList<PdfOutlineItem>> GetOutlineAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetOutlineAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// What the open document says about itself, such as its title and author, and its file's size. It waits for a
    /// document being opened, and the task fails, rather than reporting through <see cref="TbPdfViewer.OnError"/>, if
    /// the properties can't be read.
    /// </summary>
    public Task<PdfDocumentProperties> GetPropertiesAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetPropertiesAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// The files attached to the open document as a whole, in the document's order, or an empty list if it has none.
    /// Files attached to a single page, which PDF readers mark with a paperclip, aren't included. It waits and fails as
    /// <see cref="GetPropertiesAsync"/> does.
    /// </summary>
    public Task<IReadOnlyList<PdfAttachment>> GetAttachmentsAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetAttachmentsAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// The open document's layers as they show now, in the order and under the headings the document lists them in, or
    /// an empty list if it has none. Maps, drawings and documents in several languages often have them. It waits and
    /// fails as <see cref="GetPropertiesAsync"/> does.
    /// </summary>
    public Task<IReadOnlyList<PdfLayer>> GetLayersAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetLayersAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Shows or hides layers, on the pages and in print, until another document opens. <paramref name="ids"/> are their
    /// <see cref="PdfLayer.Id"/>s. Showing a layer hides those the document says can't show with it, such as the same
    /// text in another language. The file itself doesn't change, so a download doesn't include the change. It waits for
    /// a document being opened, and completes once the page shown has changed. A failure is reported through
    /// <see cref="TbPdfViewer.OnError"/>, and an ID that no layer has leaves every layer as it was.
    /// </summary>
    public Task SetLayersVisibleAsync(IEnumerable<string> ids, bool visible) =>
        SendAsync(backend => backend.SetLayersVisibleAsync([.. ids], visible));

    /// <summary>
    /// Shows the layers as the document has them, undoing <see cref="SetLayersVisibleAsync"/> and what the user changed
    /// in the side panel.
    /// </summary>
    public Task ResetLayersAsync() => SendAsync(backend => backend.ResetLayersAsync());

    /// <summary>
    /// Saves an attached file to the user's device under its own name. <paramref name="id"/> is its
    /// <see cref="PdfAttachment.Id"/>. The browser has the file's bytes, so none cross a Blazor Server circuit.
    /// </summary>
    public Task DownloadAttachmentAsync(string id) => SendAsync(backend => backend.DownloadAttachmentAsync(id));

    /// <summary>
    /// Copies an attached file to a stream, as <see cref="CopyDocumentToAsync"/> does the document.
    /// <paramref name="id"/> is its <see cref="PdfAttachment.Id"/>, and the task fails if no attachment has that
    /// ID, or if the file is larger than <paramref name="maximumSize"/> bytes, 1 GiB unless you give another. The file
    /// comes from whoever made the document, so treat it as you would a file the user uploads.
    /// </summary>
    public Task CopyAttachmentToAsync(string id, Stream destination, long maximumSize = DefaultMaximumDocumentSize,
        CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.CopyAttachmentToAsync(id, destination, maximumSize, cancellationToken),
            cancellationToken);

    /// <summary>
    /// The address of an image of page <paramref name="page"/>, counting from 1, <paramref name="width"/> CSS pixels wide,
    /// for an <c>img</c>. The browser draws it and keeps it until the document closes, so no image crosses a Blazor
    /// Server circuit. It shows the page at the rotation <see cref="SetPageRotationAsync"/> set for it, if any, or else as
    /// the document has it, never with the viewing rotation. It waits for a document being opened, and the task fails,
    /// rather than reporting through <see cref="TbPdfViewer.OnError"/>, for a page the document doesn't have. The image
    /// keeps the document's own colors and layers; <see cref="GetShownThumbnailUrlAsync"/> gives one that matches the
    /// pages.
    /// </summary>
    public Task<string> GetThumbnailUrlAsync(int page, int width, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetThumbnailUrlAsync(page, width, false, cancellationToken), cancellationToken);

    /// <summary>
    /// The address of an image like <see cref="GetThumbnailUrlAsync"/>'s, in the colors and with the layers the pages
    /// show now, for a page panel of your own. The side panel uses it too. Ask again when <see cref="PagesRecolored"/>
    /// is raised.
    /// </summary>
    public Task<string> GetShownThumbnailUrlAsync(int page, int width, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetThumbnailUrlAsync(page, width, true, cancellationToken), cancellationToken);

    /// <summary>
    /// Chooses what the pointer does: <see cref="PdfTool.Select"/>, <see cref="PdfTool.DrawRectangle"/> or
    /// <see cref="PdfTool.None"/>. With the draw tool, <paramref name="drawDefaults"/> gives the regions the user draws
    /// their kind, label and style.
    /// </summary>
    public Task SetToolAsync(PdfTool tool, PdfDrawDefaults? drawDefaults = null) =>
        SendAsync(backend => backend.SetToolAsync(tool, drawDefaults));

    /// <summary>
    /// Copies the original document to a stream, such as an upload to your own storage. The bytes cross the circuit in
    /// chunks, so this needs no change to the hub's message size limit, but it's still slower than sending them over
    /// HTTP.
    /// </summary>
    public Task CopyDocumentToAsync(Stream destination, long maximumSize = DefaultMaximumDocumentSize,
        CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.CopyDocumentToAsync(destination, maximumSize, cancellationToken), cancellationToken);

    /// <summary>
    /// Moves a region as an arrow key does: by a distance in page units as displayed, so positive
    /// <paramref name="deltaX"/> is right and positive <paramref name="deltaY"/> is down on screen at any rotation.
    /// The region stays on its page, and a locked or hidden region doesn't move. The move is reported through
    /// <see cref="TbPdfViewer.OnRegionsChanged"/> as the user's <see cref="EditGesture.Nudge"/>, which carries the
    /// rectangle it ended up with. Completes once the move has been applied, and fails if the region doesn't exist.
    /// </summary>
    public Task MoveRegionByAsync(string id, double deltaX, double deltaY) =>
        SendAsync(backend => backend.MoveRegionByAsync(id, deltaX, deltaY));

    /// <summary>
    /// Keeps a draft from <see cref="TbPdfViewer.OnRegionDrawn"/> as it was drawn. It becomes a region the user added,
    /// so it's reported through <see cref="TbPdfViewer.OnRegionsChanged"/>, and with <see cref="TbPdfViewer.Regions"/>
    /// set it has to go into your list like any other. Does nothing if the draft is gone.
    /// </summary>
    public Task CommitDraftAsync(string id) => SendAsync(backend => backend.CommitDraftAsync(id));

    /// <summary>
    /// Discards a draft from <see cref="TbPdfViewer.OnRegionDrawn"/> without waiting for its handler to finish. Does
    /// nothing if the draft is gone.
    /// </summary>
    public Task DiscardDraftAsync(string id) => SendAsync(backend => backend.DiscardDraftAsync(id));

    /// <summary>Selects one region, or none when given null.</summary>
    public Task SelectRegionAsync(string? id) => SelectRegionsAsync(id is null ? [] : [id]);

    /// <summary>Selects exactly these regions. Handles appear only when one region is selected.</summary>
    public Task SelectRegionsAsync(IEnumerable<string> ids) => SendAsync(backend => backend.SelectRegionsAsync(ids));

    /// <summary>
    /// Every selected region's ID, in the order selected. This is the selection when the browser answers, which can be
    /// newer than the <see cref="TbPdfViewer.OnSelectionChanged"/> notification being handled. The IDs cross the
    /// circuit as a stream, so a large selection needs no change to the hub's message size limit.
    /// </summary>
    public Task<IReadOnlyList<string>> GetSelectedRegionIdsAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GetSelectedRegionIdsAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Searches every page for the text, then moves to the first match on or after the current page, or else the first
    /// of all. The viewer turns or scrolls to it, highlights every match on the pages near the view, with the current
    /// one drawn differently, and announces the result to screen readers, such as "4 of 17". Whitespace in the query
    /// matches any run of whitespace, so a phrase can match across a line break, and an empty or blank query ends the
    /// search. Completes with the result once the match is shown, which also goes to
    /// <see cref="TbPdfViewer.OnSearchChanged"/>. A search that a newer one or <see cref="ClearSearchAsync"/> replaces
    /// completes with the result of what replaced it. Fails if no document is open, and waits for one that is opening.
    /// Canceling stops the wait, not the search.
    /// </summary>
    public Task<PdfSearchResult> SearchAsync(string query, PdfSearchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Searches++;
        return RunAsync(backend => backend.SearchAsync(query, options, cancellationToken), cancellationToken);
    }

    /// <summary>How many searches have been started, which tells a new one's result from a move between matches.
    /// </summary>
    internal int Searches { get; private set; }

    /// <summary>
    /// Moves to the next match, wrapping from the last back to the first, once any search under way has finished, and
    /// completes with the result once the match is shown. Without a search, it does nothing and completes with an empty result.
    /// Canceling stops the wait, not the move.
    /// </summary>
    public Task<PdfSearchResult> NextMatchAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.NextMatchAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Moves to the previous match, wrapping from the first around to the last, as <see cref="NextMatchAsync"/> does.
    /// </summary>
    public Task<PdfSearchResult> PreviousMatchAsync(CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.PreviousMatchAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Moves to the match at position <paramref name="index"/>, counting from 1 like
    /// <see cref="PdfSearchResult.Index"/>, or stays at the current one if there's no match there. Otherwise it works as
    /// <see cref="NextMatchAsync"/> does.
    /// </summary>
    public Task<PdfSearchResult> GoToMatchAsync(int index, CancellationToken cancellationToken = default) =>
        RunAsync(backend => backend.GoToMatchAsync(index, cancellationToken), cancellationToken);

    /// <summary>
    /// The search's matches in the document's order, each with the text around it, for a list of results of your own.
    /// It waits for any search under way to finish. The list is empty without a search, or when
    /// <paramref name="start"/> is past the last match.
    /// </summary>
    /// <param name="start">The position of the first match to give, counting from 1.</param>
    /// <param name="count">How many matches to give at most, such as those one screen of the list shows.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is less than 1, or
    /// <paramref name="count"/> is negative.</exception>
    public Task<IReadOnlyList<PdfSearchMatch>> GetSearchMatchesAsync(int start, int count,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(start, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return RunAsync(backend => backend.GetSearchMatchesAsync(start, count, cancellationToken), cancellationToken);
    }

    /// <summary>Ends the search and removes its highlights.</summary>
    public Task ClearSearchAsync() => SendAsync(backend => backend.ClearSearchAsync());

    internal Task ZoomByAsync(double factor) => SendAsync(backend => backend.ZoomByAsync(factor));

    internal Task RotateByAsync(int degrees) => SendAsync(backend => backend.RotateByAsync(degrees));

    /// <summary>
    /// Starts sending commands to a viewer, beginning with those that have been waiting, and tells it each time a page's
    /// rotation or the zoom is set, or the document is to open again.
    /// </summary>
    internal void Attach(object viewer, IViewerBackend backend, Action pageRotationsChanged,
        Action<double?, PdfZoomMode?> zoomSet, Func<Task> reload)
    {
        if (_viewer is not null && _viewer != viewer)
        {
            throw new InvalidOperationException("This controller already drives another viewer. Give each its own.");
        }
        _viewer = viewer;
        _backend = backend;
        _pageRotationsChanged = pageRotationsChanged;
        _zoomSet = zoomSet;
        _reload = reload;
        // Each call reaches the browser before the next starts, because sending happens before a command first waits.
        var waiting = _waiting.ToArray();
        _waiting.Clear();
        foreach (var command in waiting)
        {
            _ = command(backend);
        }
    }

    /// <summary>
    /// Stops sending commands to a viewer. Later commands wait for the next viewer to take this controller.
    /// </summary>
    internal void Detach(object viewer)
    {
        if (_viewer == viewer)
        {
            _viewer = null;
            _backend = null;
            _pageRotationsChanged = null;
            _zoomSet = null;
            _reload = null;
            SetState(0, 0);
            SetSearchResult(null);
            SetPagesAreDark(false);
            SetIsFullScreen(false);
        }
    }

    /// <summary>The rotation <see cref="SetPageRotationAsync"/> set for a page of the open document, if any.</summary>
    internal PageRotation? PageRotationOf(int page) => _pageRotations.TryGetValue(page, out var rotation) ? rotation : null;

    /// <summary>Takes the page rotations another controller set for the open document.</summary>
    internal void TakePageRotations(PdfViewerController previous)
    {
        foreach (var (page, rotation) in previous._pageRotations)
        {
            _pageRotations[page] = rotation;
        }
    }

    /// <summary>Records the zoom the viewer reported, raising <see cref="StateChanged"/>.</summary>
    internal void SetZoom(double? zoom, PdfZoomMode? mode)
    {
        (Zoom, ZoomMode) = (zoom, mode);
        StateChanged?.Invoke();
    }

    /// <summary>Records what the viewer reported, raising <see cref="StateChanged"/> if anything changed.</summary>
    internal void SetState(int pageCount, int currentPage)
    {
        if (pageCount == 0)
        {
            _pageRotations.Clear();
        }
        if (pageCount == PageCount && currentPage == CurrentPage)
        {
            return;
        }
        PageCount = pageCount;
        CurrentPage = currentPage;
        if (pageCount == 0)
        {
            (Zoom, ZoomMode) = (null, null);
        }
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Records the search's result as the viewer reported it, raising <see cref="StateChanged"/> if it changed. An empty
    /// query means there's no search.
    /// </summary>
    internal void SetSearchResult(PdfSearchResult? result)
    {
        result = result is { Query: "" } ? null : result;
        if (result == SearchResult)
        {
            return;
        }
        SearchResult = result;
        StateChanged?.Invoke();
    }

    /// <summary>Records whether the pages show dark, raising <see cref="StateChanged"/> if that changed.</summary>
    internal void SetPagesAreDark(bool dark)
    {
        if (dark == PagesAreDark)
        {
            return;
        }
        PagesAreDark = dark;
        StateChanged?.Invoke();
    }

    /// <summary>Records whether the viewer fills the screen, raising <see cref="StateChanged"/> if that changed.
    /// </summary>
    internal void SetIsFullScreen(bool on)
    {
        if (on == IsFullScreen)
        {
            return;
        }
        IsFullScreen = on;
        StateChanged?.Invoke();
    }

    /// <summary>Records that the pages changed colors, layers or pixel ratio, raising <see cref="PagesRecolored"/> too.
    /// </summary>
    internal void RecolorPages(bool dark)
    {
        SetPagesAreDark(dark);
        PagesRecolored?.Invoke();
    }

    private Task SendAsync(Func<IViewerBackend, Task> command) => RunAsync(command, CancellationToken.None);

    private Task RunAsync(Func<IViewerBackend, Task> command, CancellationToken cancellationToken) =>
        RunAsync(async backend =>
        {
            await command(backend);
            return true;
        }, cancellationToken);

    /// <summary>Runs a command now if a viewer has this controller, and otherwise once one does.</summary>
    private Task<T> RunAsync<T>(Func<IViewerBackend, Task<T>> command, CancellationToken cancellationToken)
    {
        if (_backend is not null)
        {
            return command(_backend);
        }
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        _waiting.Add(async backend =>
        {
            try
            {
                if (!completion.Task.IsCompleted)
                {
                    completion.TrySetResult(await command(backend));
                }
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
            finally
            {
                await registration.DisposeAsync();
            }
        });
        return completion.Task;
    }

    /// <summary>A cast can put any integer in a <see cref="PageRotation"/>, but only quarter turns are valid.</summary>
    private static void ThrowIfUndefined(PageRotation rotation)
    {
        if (!Enum.IsDefined(rotation))
        {
            throw new ArgumentOutOfRangeException(nameof(rotation), rotation, "Rotation must be a quarter turn.");
        }
    }
}

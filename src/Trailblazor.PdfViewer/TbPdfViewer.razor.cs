using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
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
    // Counts the documents asked for, so a read for an earlier one is told apart even when both have the same source.
    private int _openings;
    // A file the user opened from the toolbar, shown instead of Source until Source changes.
    private PdfSource? _chosenSource;
    private PdfSource? _lastSource;
    private ElementReference _openInput;
    private PasswordRequiredArgs? _passwordPrompt;
    // The open document's outline, once the side panel has read it.
    private IReadOnlyList<OutlineNode>? _outline;
    private bool _outlineFailed;
    private bool _readingOutline;
    // The open document's attached files, once the side panel has read them.
    private IReadOnlyList<PdfAttachment>? _attachments;
    private bool _attachmentsFailed;
    private bool _readingAttachments;
    // What the properties dialog shows, or null while it's closed.
    private PdfDocumentProperties? _properties;
    private bool _fullScreenAvailable = true;
    private IReadOnlyCollection<string> _outlineSelection = [];
    private int? _outlinePage;
    private string _password = "";
    private PdfViewerOptions? _sentOptions;
    // The script's limits for a zoom.
    internal const double MinimumZoom = 0.1;
    internal const double MaximumZoom = 10;

    // The zoom last shown or set, as a choice of the zoom menu, which the next document opens at when KeepZoom is on.
    private string? _lastZoom;
    private ViewerLabelTexts? _sentLabels;
    private ViewerSubscriptions _sentSubscriptions;
    /// <summary>The layout the browser has, which starts as the continuous one.</summary>
    private PdfLayout _sentLayout = PdfLayout.Continuous;
    /// <summary>The spread asked for last, by <see cref="Spread"/> or the toolbar's menu.</summary>
    private PdfSpread _spread;
    /// <summary>The value of <see cref="Spread"/> last acted on, so only a new one replaces the user's choice.
    /// </summary>
    private PdfSpread _givenSpread;
    private PdfSpread _sentSpread;
    /// <summary>The colors asked for last, by <see cref="PageColors"/> or the toolbar's button.</summary>
    private PdfPageColors _pageColors;
    /// <summary>The value of <see cref="PageColors"/> last acted on, so only a new one replaces the user's choice.
    /// </summary>
    private PdfPageColors _givenPageColors;
    private PdfPageColors _sentPageColors;
    /// <summary>Whether the browser shows the pages dark, which with <see cref="PdfPageColors.Theme"/> only it knows.
    /// </summary>
    private bool _pagesDark;
    /// <summary>Goes up to have the thumbnails drawn again: when the pages' colors or layers change, or when one failed
    /// and a missing part of the document has loaded since.</summary>
    private int _pageLookChanges;
    private bool _thumbnailFailed;
    private PdfRegionStyle? _sentRegionStyle;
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
    /// <summary>How many values of <see cref="SelectedRegionId"/> the browser is applying.</summary>
    private int _selectionsInFlight;
    /// <summary>
    /// The sequence of the browser's selection once it applied the latest value of <see cref="SelectedRegionId"/>. A
    /// selection the application's code made before that has been replaced.
    /// </summary>
    private long _appliedSelectionSequence;
    /// <summary>
    /// A selection made by code that the browser reported while a value of <see cref="SelectedRegionId"/> was on its
    /// way. The browser reports a value before its call returns, so only the returned sequence tells whether this is
    /// that value's own report or an older one.
    /// </summary>
    private (long Sequence, string? Id)? _reportInFlight;
    /// <summary>
    /// Whether a document has been asked for and hasn't loaded yet. Region changes arriving meanwhile were made in the
    /// document before it, which has gone.
    /// </summary>
    private bool _awaitingDocument;
    /// <summary>Whether the last document asked for failed to open, or closed on an error.</summary>
    private bool _openFailed;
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
    /// Which pages show side by side, in either <see cref="Layout"/>. <see cref="PdfSpread.None"/>, the default, shows
    /// one page across. A pair starts on the right in a document that says it reads from right to left, and in a
    /// right-to-left app when the document doesn't say. Changing it rebuilds the pages as <see cref="Layout"/> does.
    /// The toolbar's menu changes it too; bind it with <c>@bind-Spread</c> to keep the user's choice.
    /// </summary>
    [Parameter] public PdfSpread Spread { get; set; }

    /// <summary>Raised with each choice the user makes from the toolbar's Page view menu.</summary>
    [Parameter] public EventCallback<PdfSpread> SpreadChanged { get; set; }

    /// <summary>Whether the toolbar has a menu that chooses the <see cref="Spread"/>. On by default.</summary>
    [Parameter] public bool ShowSpread { get; set; } = true;

    /// <summary>
    /// Which colors the pages show in. <see cref="PdfPageColors.Original"/>, the default, keeps the document's own,
    /// <see cref="PdfPageColors.Dark"/> shows light text on dark paper, and <see cref="PdfPageColors.Theme"/> does so
    /// while the app's theme is dark. The toolbar's button and <see cref="PdfViewerShortcuts.DarkPages"/> change it too,
    /// to <see cref="PdfPageColors.Dark"/> or <see cref="PdfPageColors.Original"/>, so after a press the pages no longer
    /// follow the theme until this gets a new value. Bind it with <c>@bind-PageColors</c> to keep the user's choice.
    /// </summary>
    [Parameter] public PdfPageColors PageColors { get; set; }

    /// <summary>Raised when the user changes the pages' colors with the toolbar's button or
    /// <see cref="PdfViewerShortcuts.DarkPages"/>, with <see cref="PdfPageColors.Dark"/> or
    /// <see cref="PdfPageColors.Original"/>. It isn't raised as the theme changes;
    /// <see cref="PdfViewerController.PagesAreDark"/> follows both.</summary>
    [Parameter] public EventCallback<PdfPageColors> PageColorsChanged { get; set; }

    /// <summary>
    /// Whether the viewer offers dark pages, with a toolbar button that switches between them and the document's own
    /// colors, and <see cref="PdfViewerShortcuts.DarkPages"/> if it has a key. On by default.
    /// </summary>
    [Parameter] public bool ShowPageColors { get; set; } = true;

    /// <summary>
    /// Whether the viewer shows its toolbar: page buttons and field, zoom and rotation, and the buttons
    /// the other <c>Show</c> parameters add. On by default. With it off, the controller's methods and the
    /// keyboard shortcuts still work, so an app can build its own.
    /// </summary>
    [Parameter] public bool ShowToolbar { get; set; } = true;

    /// <summary>
    /// Whether the viewer offers to download the document, with a toolbar button and its shortcut. On by default, as in
    /// browsers' own PDF viewers. With it off, <see cref="PdfViewerController.DownloadAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowDownload { get; set; } = true;

    /// <summary>
    /// The file name the Download button and its shortcut save the app's document under. By default it's the URL's
    /// last segment, or <c>document.pdf</c> for a stream source, whose URL is the viewer's own. A file the user opened
    /// with <see cref="ShowOpen"/> keeps its own name.
    /// </summary>
    [Parameter] public string? DownloadFileName { get; set; }

    /// <summary>
    /// Whether the viewer offers to print the document, with a toolbar button and its shortcut. On by default, as in
    /// browsers' own PDF viewers. With it off, <see cref="PdfViewerController.PrintAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowPrint { get; set; } = true;

    /// <summary>
    /// Whether the viewer offers to fill the screen, with a toolbar button, and
    /// <see cref="PdfViewerShortcuts.FullScreen"/> if it has a key. On by default. The button is left out where the
    /// browser has no full screen for a page, such as Safari on iPhone. With it off,
    /// <see cref="PdfViewerController.SetFullScreenAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowFullScreen { get; set; } = true;

    /// <summary>Raised when the viewer fills the screen, with true, and when it's back on the page, with false, whether
    /// from the toolbar, a shortcut, your code or the user's Escape.</summary>
    [Parameter] public EventCallback<bool> OnFullScreenChanged { get; set; }

    /// <summary>
    /// Whether the viewer offers the document's properties, with a toolbar button that opens a dialog: its title, author,
    /// dates, size and anything else it says about itself. On by default, as in browsers' own PDF viewers. With it off,
    /// <see cref="PdfViewerController.GetPropertiesAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowProperties { get; set; } = true;

    /// <summary>
    /// Whether the side panel has a tab that lists the files attached to the document, each with a button that downloads
    /// it. The tab shows only for a document with attached files. On by default. With it off,
    /// <see cref="PdfViewerController.GetAttachmentsAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowAttachments { get; set; } = true;

    /// <summary>
    /// Whether the side panel has a tab that lists the document's layers, each with a checkbox that shows or hides it.
    /// The tab shows only for a document with layers. On by default. With it off,
    /// <see cref="PdfViewerController.GetLayersAsync"/> and <see cref="PdfViewerController.SetLayersVisibleAsync"/>
    /// still work.
    /// </summary>
    [Parameter] public bool ShowLayers { get; set; } = true;

    /// <summary>
    /// Raised when layers are shown or hidden, or go back to how the document has them, whether from the side panel or
    /// your code. <see cref="PdfViewerController.GetLayersAsync"/> says which show now.
    /// </summary>
    [Parameter] public EventCallback OnLayersChanged { get; set; }

    /// <summary>
    /// Whether the viewer asks for the password of a document that needs one, in a dialog. On by default. With it off
    /// and no <see cref="OnPasswordRequired"/> handler, such a document fails with
    /// <see cref="PdfErrorCode.PasswordRequired"/>.
    /// </summary>
    [Parameter] public bool ShowPasswordPrompt { get; set; } = true;

    /// <summary>
    /// Whether the toolbar offers a side panel with a thumbnail of each page and the document's outline. On by default.
    /// </summary>
    [Parameter] public bool ShowSidePanel { get; set; } = true;

    /// <summary>
    /// Whether the side panel is open. Bind it with <c>@bind-SidePanelOpen</c> to open or close it from code and to know
    /// when the user does; the toolbar's button and the find bar's Results button change it too. It shows while a
    /// document is open and <see cref="ShowSidePanel"/> is on.
    /// </summary>
    [Parameter] public bool SidePanelOpen { get; set; }

    /// <summary>Raised when the user opens or closes the side panel, with the toolbar's button or the find bar's
    /// Results button.</summary>
    [Parameter] public EventCallback<bool> SidePanelOpenChanged { get; set; }

    /// <summary>
    /// Whether the viewer offers to find text in the document, with a toolbar button,
    /// <see cref="PdfViewerShortcuts.Search"/> and the find bar they open. On by default, as in browsers' own PDF
    /// viewers. Turn it off in an app that builds its own search from <see cref="PdfViewerController.SearchAsync"/>,
    /// which still works.
    /// </summary>
    [Parameter] public bool ShowSearch { get; set; } = true;

    /// <summary>
    /// Whether the find bar is open. Bind it with <c>@bind-SearchOpen</c> to open or close it from code, such as from
    /// the app's own toolbar, and to know when the user does. Opening it after the first render moves focus to its
    /// field, and closing it ends the search. It shows only while <see cref="ShowSearch"/> is on.
    /// </summary>
    [Parameter] public bool SearchOpen { get; set; }

    /// <summary>Raised when the user opens or closes the find bar.</summary>
    [Parameter] public EventCallback<bool> SearchOpenChanged { get; set; }

    /// <summary>
    /// Whether the side panel has a tab that lists a search's matches, each with its page and the text around it, and
    /// the find bar has a button that opens it. Choosing a match goes to it. The tab shows while there's a search,
    /// including one your code started with <see cref="PdfViewerController.SearchAsync"/>. On by default, and it needs
    /// <see cref="ShowSidePanel"/>. With it off, <see cref="PdfViewerController.GetSearchMatchesAsync"/> still works.
    /// </summary>
    [Parameter] public bool ShowSearchResults { get; set; } = true;

    /// <summary>
    /// Whether the viewer offers to open a PDF from the user's device, with a toolbar button and its shortcut. The file
    /// replaces the document on display until <see cref="Source"/> changes. Off by default, since most apps choose the
    /// document.
    /// </summary>
    [Parameter] public bool ShowOpen { get; set; }

    /// <summary>
    /// The keyboard shortcuts, which act while focus is in the viewer. Change one with
    /// <c>PdfViewerShortcuts.Default with { Download = "Mod+Shift+S" }</c>, or set one to null to turn it off. A feature
    /// that's switched off has no shortcut. Each key must be one <see cref="TbHotkey"/> can read, and no two actions can
    /// share a key.
    /// </summary>
    [Parameter] public PdfViewerShortcuts Shortcuts { get; set; } = PdfViewerShortcuts.Default;

    /// <summary>
    /// How every region is drawn where its own <see cref="PdfRegion.Style"/> leaves a value null, so one setting colors
    /// them all. Changing it redraws the regions at once. Null keeps the viewer's default, a solid blue border 2 pixels
    /// wide, which the <c>--tb-pdf-region-*</c> custom properties can change too.
    /// </summary>
    [Parameter] public PdfRegionStyle? RegionStyle { get; set; }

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
    /// with this region selected. When several parts of a page set the value one after another, the latest value
    /// wins: the browser's report of a selection made by code, from this value or the controller, isn't written back
    /// once a newer value has replaced it. A selection the user makes is always written back.
    /// </summary>
    [Parameter] public string? SelectedRegionId { get; set; }

    /// <summary>
    /// Raised whenever the selection changes, with the ID of the region selected last, or null when none is.
    /// A selection made from code that a newer <see cref="SelectedRegionId"/> has replaced isn't raised.
    /// </summary>
    [Parameter] public EventCallback<string?> SelectedRegionIdChanged { get; set; }

    /// <summary>Raised when the document has opened, which can be before its first page has painted.</summary>
    [Parameter] public EventCallback<DocumentLoadedArgs> OnDocumentLoaded { get; set; }

    /// <summary>
    /// Raised when the current page changes, with its number, whether a page turn or scrolling changed it.
    /// </summary>
    [Parameter] public EventCallback<int> OnPageChanged { get; set; }

    /// <summary>
    /// Raised when the document can't open, a page can't load or paint, or a command such as a download fails. A page
    /// that failed because the connection dropped is shown once the connection is back, or when the user chooses Retry.
    /// </summary>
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
    /// Raised when a search from the find bar or <see cref="PdfViewerController.SearchAsync"/> has found its matches,
    /// after each move to another match, even when there's one match or none, and when the search ends,
    /// which a new document also does. An ended search's result has an empty <see cref="PdfSearchResult.Query"/>.
    /// </summary>
    [Parameter] public EventCallback<PdfSearchResult> OnSearchChanged { get; set; }

    /// <summary>
    /// Raised when the zoom the viewer shows changes, whether from the toolbar, a shortcut, Ctrl and the wheel, a
    /// pinch, your code, or a fit mode adjusting to the viewer's size. <see cref="PdfViewerController.Zoom"/> follows
    /// it too.
    /// </summary>
    [Parameter] public EventCallback<ZoomChangedArgs> OnZoomChanged { get; set; }

    /// <summary>
    /// Raised when a document needs a password, and again after a wrong one. The viewer waits for
    /// <see cref="PdfViewerController.SubmitPasswordAsync"/> or <see cref="PdfViewerController.CancelPasswordAsync"/>.
    /// With <see cref="ShowPasswordPrompt"/> off, a handler is how an app asks in its own way.
    /// </summary>
    [Parameter] public EventCallback<PasswordRequiredArgs> OnPasswordRequired { get; set; }

    /// <summary>
    /// A label this viewer is counted under, such as <c>"statement-viewer"</c>, through the <c>Trailblazor</c> meter:
    /// in <c>trailblazor.control.shown</c> when it first renders, and in <c>trailblazor.control.used</c> for each
    /// document it opens (<c>open</c>), each page change (<c>page</c>), each zoom from its toolbar, with Ctrl and the
    /// wheel or by a pinch (<c>zoom</c>), each quarter turn from its toolbar or a shortcut (<c>rotate</c>), each
    /// search from its find bar (<c>search</c>), and each region the user draws (<c>draw</c>), moves (<c>move</c>),
    /// resizes (<c>resize</c>) or deletes (<c>delete</c>). Its other buttons, menus and tabs count <c>retry</c>,
    /// <c>download</c>, <c>print</c>, <c>side_panel</c>, <c>search_results</c>, <c>page_spread</c>, <c>dark_pages</c>,
    /// <c>enter_full_screen</c>, <c>properties</c>, <c>download_attachment</c>, <c>toggle_layer</c> and
    /// <c>reset_layers</c>. Each document's load is timed in
    /// <c>trailblazor.load.duration</c> and runs in a <c>TbPdfViewer load</c> span from the <c>Trailblazor</c> source,
    /// and a document that can't open is counted in <c>trailblazor.control.failed</c>, with its
    /// <see cref="PdfErrorCode"/> as <c>error.type</c>, such as <c>network</c>. Nothing in a document, no
    /// text searched for and no URL is recorded.</summary>
    [Parameter] public string? TelemetryName { get; set; }

    /// <summary>The words it shows and says, in place of the app's text for the <see cref="TbStrings"/> keys.
    /// </summary>
    [Parameter] public PdfViewerLabels Labels { get; set; } = new();

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    // The viewer can render without AddTrailblazor, and then shows its English text.
    private ITbLocalizer? Localizer => field ??= Services.GetService<ITbLocalizer>();

    private ViewerLabelTexts ScriptLabels => new(Text(Labels.Viewer, TbStrings.PdfViewerLabel),
        Text(Labels.PageOf, TbStrings.PdfViewerPageOf), Text(Labels.PageFailed, TbStrings.PdfViewerPageFailed),
        Text(Labels.Retry, TbStrings.PdfViewerRetry), Text(Labels.Regions, TbStrings.PdfViewerRegions),
        Text(Labels.Region, TbStrings.PdfViewerRegion), Text(Labels.RegionMoved, TbStrings.PdfViewerRegionMoved),
        Text(Labels.RegionResized, TbStrings.PdfViewerRegionResized),
        Text(Labels.SearchResult, TbStrings.PdfViewerSearchResult), Text(Labels.NoMatches, TbStrings.PdfViewerNoMatches),
        Text(Labels.Link, TbStrings.PdfViewerLink), Text(Labels.PageLink, TbStrings.PdfViewerPageLink),
        Text(Labels.Note, TbStrings.PdfViewerNote), Text(Labels.NoteBy, TbStrings.PdfViewerNoteBy),
        Text(Labels.KeyboardDraw, TbStrings.PdfViewerKeyboardDraw), Text(Labels.NewRegion, TbStrings.PdfViewerNewRegion),
        Text(Labels.KeyboardDrawCanceled, TbStrings.PdfViewerKeyboardDrawCanceled),
        Text(Labels.KeyboardDrawKept, TbStrings.PdfViewerKeyboardDrawKept),
        Text(Labels.Placing, TbStrings.PdfViewerPlacing), Text(Labels.FullScreenOn, TbStrings.PdfViewerFullScreenOn),
        Text(Labels.FullScreenOff, TbStrings.PdfViewerFullScreenOff));

    private string Text(string? label, string key) => label ?? Localizer?[key] ?? TbStrings.English(key);

    private PdfViewerController ActiveController => Controller ?? _ownController;

    private PdfViewerOptions CurrentOptions => Options ?? DefaultOptions;

    /// <summary>
    /// With <see cref="Regions"/> set, the user's changes are needed even without a handler, to know what the browser
    /// has, and with a <see cref="TelemetryName"/>, to count them.
    /// </summary>
    private ViewerSubscriptions CurrentSubscriptions =>
        new(OnRegionsChanged.HasDelegate || Regions is not null || TelemetryName is not null,
            OnSelectionChanged.HasDelegate || SelectedRegionIdChanged.HasDelegate, OnRegionDrawn.HasDelegate,
            OnDeleteRequested.HasDelegate, TelemetryName is not null, ShowPasswordPrompt || OnPasswordRequired.HasDelegate);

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
        CheckShortcuts();
        if (Spread != _givenSpread)
        {
            _givenSpread = _spread = Spread;
        }
        if (PageColors != _givenPageColors)
        {
            _givenPageColors = _pageColors = PageColors;
        }
        if (!Equals(Source, _lastSource))
        {
            _lastSource = Source;
            _chosenSource = null;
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
        next.SetZoom(previous.Zoom, previous.ZoomMode);
        next.SetPagesAreDark(previous.PagesAreDark);
        next.SetIsFullScreen(previous.IsFullScreen);
        next.TakePageRotations(previous);
        previous.Detach(this);
        await SendChangesAsync(_backend);
        // If the viewer was disposed or swapped controllers again during the wait, this controller never takes over
        // and gives up the state it was handed.
        if (_disposed || _attachedController != next)
        {
            next.SetState(0, 0);
            next.SetSearchResult(null);
            next.SetZoom(null, null);
            next.SetPagesAreDark(false);
            next.SetIsFullScreen(false);
            return;
        }
        next.Attach(this, _backend, PageRotationsChanged, ZoomSet, ReloadAsync);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        Telemetry.Rendered(TelemetryName);
        if (_focusSearch && _searchField is not null)
        {
            _focusSearch = false;
            await _searchField.SelectTextAsync();
            if (!HasSearch)
            {
                await SearchAgainAsync();
            }
        }
        if (!firstRender)
        {
            // The one place the side panel's lists are read, so they're read however the panel came to show.
            await Task.WhenAll(OutlineWanted ? ReadOutlineAsync() : Task.CompletedTask,
                AttachmentsWanted ? ReadAttachmentsAsync() : Task.CompletedTask,
                LayersWanted ? ReadLayersAsync() : Task.CompletedTask);
            return;
        }
        var factory = Services.GetService<IViewerBackendFactory>() ?? new JsViewerBackendFactory(JS,
            Services.GetService<TimeProvider>(), Services.GetService<ILogger<TbPdfViewer>>());
        _sentOptions = CurrentOptions;
        _sentSubscriptions = CurrentSubscriptions;
        // Attaching releases what it set up itself if the viewer is disposed meanwhile, and then returns null.
        var backend = await factory.AttachAsync(_host, new ViewerNotifications(this, DispatchExceptionAsync),
            _sentOptions, _sentSubscriptions, _disposing.Token);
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
            // The browser reports the colors only as they change, and may have done so before this controller had the
            // viewer.
            _attachedController.SetPagesAreDark(_pagesDark);
            _attachedController.Attach(this, backend, PageRotationsChanged, ZoomSet, ReloadAsync);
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
            // With no document open, the viewer takes a new initial zoom at once, in place of the one it kept.
            if (!ActiveController.IsDocumentOpen && CurrentOptions.InitialZoom != _sentOptions?.InitialZoom)
            {
                _lastZoom = null;
            }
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
        if (!_disposed && _spread != _sentSpread)
        {
            _sentSpread = _spread;
            await backend.SetSpreadAsync(_sentSpread);
        }
        if (!_disposed && _pageColors != _sentPageColors)
        {
            _sentPageColors = _pageColors;
            await backend.SetPageColorsAsync(_sentPageColors);
        }
        if (!_disposed)
        {
            await FollowSearchOpenAsync(backend);
        }
        if (!_disposed && RegionStyle != _sentRegionStyle)
        {
            _sentRegionStyle = RegionStyle;
            await backend.SetRegionStyleAsync(_sentRegionStyle);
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
        var shown = _chosenSource ?? Source;
        if (!_disposed && (shown is null ? _openedSource is not null : !shown.Equals(_openedSource)))
        {
            _openedSource = shown;
            _openings++;
            _passwordPrompt = null;
            _outline = null;
            _outlineFailed = false;
            // A read still running for the last document mustn't hold up this one's.
            _readingOutline = false;
            _outlineSelection = [];
            _attachments = null;
            _attachmentsFailed = false;
            _readingAttachments = false;
            _layers = [];
            _layersVersion++;
            _properties = null;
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
            _openFailed = false;
            _draftsDiscarded.Cancel();
            _draftsDiscarded = new();
            StopServingStream();
            _load?.Finish("canceled");
            _load = null;
            if (shown is null)
            {
                await backend.CloseAsync();
            }
            else
            {
                Telemetry.Used(TelemetryName, "open");
                StartLoad();
                if (!CurrentOptions.KeepZoom)
                {
                    _lastZoom = null;
                }
                await backend.OpenAsync(Serve(shown), InitialPage);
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
            SelectionApplied applied;
            _selectionsInFlight++;
            try
            {
                applied = await backend.SelectRegionIfPresentAsync(id);
            }
            finally
            {
                _selectionsInFlight--;
            }
            _appliedSelectionSequence = Math.Max(_appliedSelectionSequence, applied.Sequence);
            var raised = false;
            if (_selectionsInFlight == 0 && _reportInFlight is var (sequence, reported))
            {
                _reportInFlight = null;
                if (sequence >= _appliedSelectionSequence && !_selectionWaiting && !_disposed)
                {
                    raised = true;
                    _reportedWhileWaiting = true;
                    await SelectedRegionIdChanged.InvokeAsync(reported);
                }
            }
            // Nothing got selected, which the browser reports only if something was selected before, so it's raised
            // here unless that report was raised above or a newer value is on its way or reported meanwhile.
            if (!applied.Present && !raised && !_selectionWaiting && !_disposed && _knownSelectedId == id)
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

    internal async Task HandlePasswordRequiredAsync(PasswordRequiredArgs args)
    {
        _passwordPrompt = ShowPasswordPrompt ? args : null;
        _password = "";
        // Shown first, so a handler that takes a while doesn't hold the prompt back.
        StateHasChanged();
        try
        {
            await OnPasswordRequired.InvokeAsync(args);
        }
        catch
        {
            // The document fails rather than waits for an answer that won't come, and the renderer gets the failure. A
            // disposed viewer has no document to give up, and a command to it would wait for a viewer that never comes.
            if (!_disposed)
            {
                await CancelPasswordAsync();
            }
            throw;
        }
    }

    private async Task SubmitPasswordAsync()
    {
        _passwordPrompt = null;
        await ActiveController.SubmitPasswordAsync(_password);
        _password = "";
    }

    private async Task CancelPasswordAsync()
    {
        _passwordPrompt = null;
        _password = "";
        await ActiveController.CancelPasswordAsync();
    }

    // Escape and the backdrop give up the prompt, as Cancel does.
    private async Task PasswordPromptOpenChanged(bool open)
    {
        if (!open && _passwordPrompt is not null)
        {
            await CancelPasswordAsync();
        }
    }

    internal async Task HandleZoomChangedAsync(ZoomChangedArgs args)
    {
        // A report can arrive after its document closed.
        if (ActiveController.IsDocumentOpen)
        {
            ActiveController.SetZoom(args.Zoom, args.Mode);
        }
        _lastZoom = ZoomChoice(args.Zoom, args.Mode);
        await OnZoomChanged.InvokeAsync(args);
        StateHasChanged();
    }

    // The script keeps a zoom set while no document is open but doesn't report it, so this keeps the same one.
    private void ZoomSet(double? zoom, PdfZoomMode? mode)
    {
        if (zoom is { } value && !double.IsFinite(value))
        {
            return;
        }
        _ = InvokeAsync(() =>
        {
            _lastZoom = ZoomChoice(zoom is { } scale ? Math.Clamp(scale, MinimumZoom, MaximumZoom) : null, mode);
            StateHasChanged();
        });
    }

    private static readonly string[] ZoomChoices = ["fit-width", "fit-page", "0.5", "0.75", "1", "1.25", "1.5", "2",
        "3", "4"];

    private string ZoomText(string choice) => choice switch
    {
        "fit-width" => Text(Labels.FitWidth, TbStrings.PdfViewerFitWidth),
        "fit-page" => Text(Labels.FitPage, TbStrings.PdfViewerFitPage),
        _ => double.Parse(choice, CultureInfo.InvariantCulture).ToString("P0", CultureInfo.CurrentCulture),
    };

    private static string? ZoomChoice(double? zoom, PdfZoomMode? mode) => (mode, zoom) switch
    {
        (PdfZoomMode.FitWidth, _) => "fit-width",
        (PdfZoomMode.FitPage, _) => "fit-page",
        (_, { } value) => Math.Round(value, 2).ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    // With no document there is no zoom, so the box shows the one the next document opens at.
    private string ZoomValue(PdfViewerController controller) => ZoomChoice(controller.Zoom, controller.ZoomMode)
        ?? (CurrentOptions.KeepZoom ? _lastZoom : null)
        ?? ZoomChoice(null, CurrentOptions.InitialZoom)!;

    private string PageCountText(int pageCount) => string.Format(CultureInfo.CurrentCulture,
        Text(Labels.PageCount, TbStrings.PdfViewerPageCount), pageCount);

    private Task GoToPageAsync(int page) => ActiveController.GoToPageAsync(page);

    // What a shortcut passes for a toolbar button's click: one without a Detail, as the keyboard makes.
    private static MouseEventArgs KeyPress { get; } = new();

    private Task ZoomByAsync(double factor, MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "zoom");
        return ActiveController.ZoomByAsync(factor);
    }

    private Task ZoomToAsync(string? choice) => choice switch
    {
        null => Task.CompletedTask,
        "fit-width" => CountZoom(ActiveController.SetZoomAsync(PdfZoomMode.FitWidth)),
        "fit-page" => CountZoom(ActiveController.SetZoomAsync(PdfZoomMode.FitPage)),
        _ => CountZoom(ActiveController.SetZoomAsync(double.Parse(choice, CultureInfo.InvariantCulture))),
    };

    private Task RotateAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "rotate");
        return ActiveController.RotateByAsync(90);
    }

    private async Task ChangeSpreadAsync(PdfSpread spread)
    {
        Telemetry.Used(TelemetryName, "page_spread");
        _spread = spread;
        if (_backend is not null)
        {
            await SendChangesAsync(_backend);
        }
        await SpreadChanged.InvokeAsync(spread);
    }

    private async Task ToggleDarkPagesAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "dark_pages");
        _pageColors = _pagesDark ? PdfPageColors.Original : PdfPageColors.Dark;
        if (_backend is not null)
        {
            await SendChangesAsync(_backend);
        }
        await PageColorsChanged.InvokeAsync(_pageColors);
    }

    internal Task HandlePageColorsChangedAsync(bool dark)
    {
        _pagesDark = dark;
        _pageLookChanges++;
        _attachedController?.RecolorPages(dark);
        StateHasChanged();
        return Task.CompletedTask;
    }

    // The thumbnails are drawn at the screen's pixel ratio, as the pages are.
    internal void HandlePixelRatioChanged()
    {
        _pageLookChanges++;
        _attachedController?.RecolorPages(_pagesDark);
        StateHasChanged();
    }

    private Task ToggleFullScreenAsync(MouseEventArgs click)
    {
        var on = !ActiveController.IsFullScreen;
        if (on)
        {
            Telemetry.Clicked(TelemetryName, click, "enter_full_screen");
        }
        return ActiveController.SetFullScreenAsync(on);
    }

    internal async Task HandleFullScreenChangedAsync(bool on)
    {
        _attachedController?.SetIsFullScreen(on);
        await OnFullScreenChanged.InvokeAsync(on);
        StateHasChanged();
    }

    internal void HandleFullScreenUnavailable()
    {
        _fullScreenAvailable = false;
        StateHasChanged();
    }

    private async Task ShowPropertiesAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "properties");
        var opening = _openings;
        var properties = await ReadOrNullAsync(ActiveController.GetPropertiesAsync());
        // The document may have closed meanwhile.
        if (opening == _openings && ActiveController.IsDocumentOpen)
        {
            _properties = properties;
            if (properties is null)
            {
                await ReportFailedReadAsync("The document's properties can't be read.");
            }
        }
    }

    private Task ReportFailedReadAsync(string message) =>
        HandleErrorAsync(new PdfError(PdfErrorCode.Command, message, DocumentClosed: false));

    private void CloseProperties() => _properties = null;

    /// <summary>The rows of the properties dialog: what the document says about itself, and its page count.</summary>
    private IEnumerable<(string Term, string Value)> PropertyRows(PdfDocumentProperties properties)
    {
        var rows = new (string Term, string? Value)[]
        {
            (Text(Labels.DocumentTitle, TbStrings.PdfViewerDocumentTitle), properties.Title),
            (Text(Labels.DocumentAuthor, TbStrings.PdfViewerDocumentAuthor), properties.Author),
            (Text(Labels.DocumentSubject, TbStrings.PdfViewerDocumentSubject), properties.Subject),
            (Text(Labels.DocumentKeywords, TbStrings.PdfViewerDocumentKeywords), properties.Keywords),
            (Text(Labels.DocumentCreated, TbStrings.PdfViewerDocumentCreated), DateText(properties.Created)),
            (Text(Labels.DocumentModified, TbStrings.PdfViewerDocumentModified), DateText(properties.Modified)),
            (Text(Labels.DocumentCreator, TbStrings.PdfViewerDocumentCreator), properties.Creator),
            (Text(Labels.DocumentProducer, TbStrings.PdfViewerDocumentProducer), properties.Producer),
            (Text(Labels.DocumentPdfVersion, TbStrings.PdfViewerDocumentPdfVersion), properties.PdfVersion),
            (Text(Labels.DocumentPageCount, TbStrings.PdfViewerDocumentPageCount),
                ActiveController.PageCount.ToString("N0", CultureInfo.CurrentCulture)),
            (Text(Labels.DocumentFileSize, TbStrings.PdfViewerDocumentFileSize),
                properties.FileSize is { } size ? SizeText(size) : null),
        };
        return rows.Where(row => !string.IsNullOrWhiteSpace(row.Value)).Select(row => (row.Term, row.Value!));

        // A culture's calendar may not reach the date: the one of Arabic (Saudi Arabia) covers 1900 to 2077.
        static string? DateText(DateTimeOffset? date)
        {
            var calendar = CultureInfo.CurrentCulture.DateTimeFormat.Calendar;
            return date?.DateTime >= calendar.MinSupportedDateTime && date?.DateTime <= calendar.MaxSupportedDateTime
                ? date.Value.ToString("f", CultureInfo.CurrentCulture) : null;
        }
    }

    // The units are the file upload's strings, so an app that renames them does so once.
    private string SizeText(long bytes)
    {
        var (unit, amount) = bytes switch
        {
            < 1_000 => (TbStrings.FileUploadBytes, bytes),
            < 1_000_000 => (TbStrings.FileUploadKilobytes, bytes / 1_000d),
            < 1_000_000_000 => (TbStrings.FileUploadMegabytes, bytes / 1_000_000d),
            _ => (TbStrings.FileUploadGigabytes, bytes / 1_000_000_000d),
        };
        return string.Format(CultureInfo.CurrentCulture, Text(null, unit),
            amount.ToString("0.#", CultureInfo.CurrentCulture));
    }

    private async Task DownloadAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "download");
        // A file the user opened keeps its own name.
        await ActiveController.DownloadAsync(_chosenSource is null ? DownloadFileName : null);
    }

    // A thumbnail's width in CSS pixels, which fits the side panel at its usual size, and the height of its row, number
    // included.
    private const int ThumbnailWidth = 120;
    private const float ThumbnailRowHeight = 200;

    private IReadOnlyList<int> Pages => [.. Enumerable.Range(1, ActiveController.PageCount)];

    // Rendered from C#, since markup can't name an internal component.
    private RenderFragment Thumbnail(int page) => builder =>
    {
        builder.OpenComponent<PdfViewerThumbnail>(0);
        builder.SetKey(page);
        builder.AddComponentParameter(1, nameof(PdfViewerThumbnail.Page), page);
        builder.AddComponentParameter(2, nameof(PdfViewerThumbnail.Name), PageName(page));
        builder.AddComponentParameter(3, nameof(PdfViewerThumbnail.Current), page == ActiveController.CurrentPage);
        builder.AddComponentParameter(4, nameof(PdfViewerThumbnail.Load), (Func<int, Task<string?>>)LoadThumbnailAsync);
        builder.AddComponentParameter(5, nameof(PdfViewerThumbnail.OnChoose),
            EventCallback.Factory.Create(this, () => GoToPageAsync(page)));
        builder.AddComponentParameter(6, nameof(PdfViewerThumbnail.Rotation), ActiveController.PageRotationOf(page));
        builder.AddComponentParameter(7, nameof(PdfViewerThumbnail.Look), _pageLookChanges);
        builder.CloseComponent();
    };

    private async Task ToggleSidePanelAsync(MouseEventArgs click)
    {
        SidePanelOpen = !SidePanelOpen;
        if (SidePanelOpen)
        {
            Telemetry.Clicked(TelemetryName, click, "side_panel");
        }
        await SidePanelOpenChanged.InvokeAsync(SidePanelOpen);
    }

    /// <summary>Whether a document is on its way, from before the viewer's script has loaded until it opens or fails.
    /// A source the browser hasn't been told of yet has nothing to do with the last one's failure.</summary>
    private bool IsOpening => !ActiveController.IsDocumentOpen && (_chosenSource ?? Source) is { } shown
        && !(_openFailed && shown.Equals(_openedSource));

    private string DocumentStatus => IsOpening ? Text(Labels.Loading, TbStrings.PdfViewerLoading)
        : _openFailed ? OpenFailedText
        : Text(Labels.NoDocument, TbStrings.PdfViewerNoDocument);

    private string OpenFailedText => Text(Labels.OpenFailed, TbStrings.PdfViewerOpenFailed);

    // Focus moves to the pages before the button that holds it goes away, so it isn't lost.
    private async Task RetryAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "retry");
        await _host.FocusAsync(preventScroll: true);
        await ReloadAsync();
    }

    /// <summary>Opens the source again, as if it had just been set.</summary>
    private Task ReloadAsync() => InvokeAsync(async () =>
    {
        if ((_chosenSource ?? Source) is not null)
        {
            _openedSource = null;
            await SendChangesAsync(_backend!);
            StateHasChanged();
        }
    });

    private bool SidePanelShows => ShowSidePanel && SidePanelOpen && ActiveController.IsDocumentOpen;

    // Whether the side panel shows and its outline has yet to be read, however the panel came to show.
    private bool OutlineWanted => SidePanelShows && _outline is null && !_outlineFailed && !_readingOutline;

    private bool AttachmentsTabShows => ShowAttachments && _attachments is { Count: > 0 };

    private bool AttachmentsWanted => SidePanelShows && ShowAttachments && _attachments is null && !_attachmentsFailed
        && !_readingAttachments;

    /// <summary>What a read of the document gives, or null for one that can't be read, as when it closed meanwhile.
    /// </summary>
    private static async Task<T?> ReadOrNullAsync<T>(Task<T> read) where T : class
    {
        try
        {
            return await read;
        }
        // A stream that stops partway times out.
        catch (Exception exception) when (exception is JSException or OperationCanceledException or TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the open document's attached files once, the first time the side panel shows. If they can't be read, the
    /// panel has no Attachments tab, as for a document without any, and <see cref="OnError"/> hears of it.
    /// </summary>
    private async Task ReadAttachmentsAsync()
    {
        _readingAttachments = true;
        var opening = _openings;
        var attachments = await ReadOrNullAsync(ActiveController.GetAttachmentsAsync());
        // Another document may have opened meanwhile. Its own read starts on the render this one asks for.
        if (opening == _openings)
        {
            _attachments = attachments;
            _attachmentsFailed = attachments is null;
            _readingAttachments = false;
            if (attachments is null && ActiveController.IsDocumentOpen)
            {
                await ReportFailedReadAsync("The document's attached files can't be read.");
            }
        }
        StateHasChanged();
    }

    private Task DownloadAttachmentAsync(string id, MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "download_attachment");
        return ActiveController.DownloadAttachmentAsync(id);
    }

    private string DownloadAttachmentText(string fileName) => string.Format(CultureInfo.CurrentCulture,
        Text(Labels.DownloadAttachment, TbStrings.PdfViewerDownloadAttachment), fileName);

    /// <summary>
    /// Reads the open document's outline once, the first time the side panel shows it. One that can't be read shows
    /// nothing, rather than an outline the document doesn't have.
    /// </summary>
    private async Task ReadOutlineAsync()
    {
        _readingOutline = true;
        var opening = _openings;
        var items = await ReadOrNullAsync(ActiveController.GetOutlineAsync());
        // Another document may have opened meanwhile. Its own read starts on the render this one asks for.
        if (opening == _openings)
        {
            _readingOutline = false;
            _outline = items is null ? null : OutlineNode.From(items, "");
            _outlineFailed = items is null;
        }
        StateHasChanged();
    }

    // Choosing an entry, by click, Space or Enter, goes to its page, as in PDF readers. The entry stays selected only
    // while its page shows, so choosing it again after the page has moved is a change the tree reports.
    private async Task FollowOutlineAsync(IReadOnlyCollection<string> keys)
    {
        _outlineSelection = keys;
        _outlinePage = null;
        if (keys.Count == 1 && Find(_outline ?? [], keys.First()) is { Item.Page: { } page })
        {
            _outlinePage = page;
            await GoToPageAsync(page);
        }

        static OutlineNode? Find(IReadOnlyList<OutlineNode> nodes, string key) =>
            nodes.Select(node => node.Key == key ? node : Find(node.Children, key))
                .FirstOrDefault(found => found is not null);
    }

    // An app's context menu around the viewer can't look up the outline's keys, so its rows carry none.
    private static readonly Dictionary<string, object> NoContextKey = new() { ["data-context-key"] = null! };

    /// <summary>An outline entry with a key from its place in the tree, as the tree view needs.</summary>
    private sealed record OutlineNode(string Key, PdfOutlineItem Item, IReadOnlyList<OutlineNode> Children)
    {
        public static IReadOnlyList<OutlineNode> From(IReadOnlyList<PdfOutlineItem> items, string prefix) =>
            [.. items.Select((item, index) => new OutlineNode($"{prefix}{index}", item,
                From(item.Items, $"{prefix}{index}.")))];
    }

    // The side panel draws a page's thumbnail again at the rotation the app set for it.
    private void PageRotationsChanged() => _ = InvokeAsync(StateHasChanged);

    // A thumbnail that can't be drawn, such as one for a document that closed meanwhile, shows its number alone.
    private async Task<string?> LoadThumbnailAsync(int page)
    {
        try
        {
            return await ActiveController.GetShownThumbnailUrlAsync(page, ThumbnailWidth);
        }
        catch (JSException)
        {
            _thumbnailFailed = true;
            return null;
        }
    }

    /// <summary>Reads again what the side panel couldn't, now that a missing part of the document has loaded.</summary>
    internal void HandleRecovered()
    {
        _outlineFailed = false;
        _attachmentsFailed = false;
        if (_layersFailed)
        {
            _layersFailed = false;
            _layersVersion++;
        }
        if (_thumbnailFailed)
        {
            _thumbnailFailed = false;
            _pageLookChanges++;
        }
        StateHasChanged();
    }

    private string PageName(int page) => string.Format(CultureInfo.CurrentCulture,
        Text(Labels.PageOf, TbStrings.PdfViewerPageOf), page, ActiveController.PageCount);

    private async Task PrintAsync(MouseEventArgs click)
    {
        Telemetry.Clicked(TelemetryName, click, "print");
        await ActiveController.PrintAsync();
    }

    private Task ChooseFileAsync() => _backend?.ChooseFileAsync(_openInput) ?? Task.CompletedTask;

    private async Task OpenChosenFile()
    {
        _chosenSource = PdfSource.FromFileInput(_openInput);
        if (_backend is not null)
        {
            await SendChangesAsync(_backend);
        }
    }

    /// <summary>The shortcuts to listen for: those with a key whose feature is on.</summary>
    private IEnumerable<(string Name, string Keys, string Description, Func<Task> Run, bool NeedsDocument)>
        ActiveShortcuts
    {
        get
        {
            var all = new (string Name, string? Keys, string Description, Func<Task> Run, bool On, bool NeedsDocument)[]
            {
                (nameof(PdfViewerShortcuts.PreviousPage), Shortcuts.PreviousPage,
                    Text(Labels.PreviousPage, TbStrings.PdfViewerPreviousPage),
                    () => ActiveController.PreviousPageAsync(), true, true),
                (nameof(PdfViewerShortcuts.NextPage), Shortcuts.NextPage,
                    Text(Labels.NextPage, TbStrings.PdfViewerNextPage), () => ActiveController.NextPageAsync(), true,
                    true),
                (nameof(PdfViewerShortcuts.ZoomOut), Shortcuts.ZoomOut, Text(Labels.ZoomOut, TbStrings.PdfViewerZoomOut),
                    () => ZoomByAsync(1 / ZoomStep, KeyPress), true, true),
                (nameof(PdfViewerShortcuts.ZoomIn), Shortcuts.ZoomIn, Text(Labels.ZoomIn, TbStrings.PdfViewerZoomIn),
                    () => ZoomByAsync(ZoomStep, KeyPress), true, true),
                (nameof(PdfViewerShortcuts.FitWidth), Shortcuts.FitWidth,
                    Text(Labels.FitWidth, TbStrings.PdfViewerFitWidth), () => ZoomToAsync("fit-width"), true, true),
                (nameof(PdfViewerShortcuts.Rotate), Shortcuts.Rotate, Text(Labels.Rotate, TbStrings.PdfViewerRotate),
                    () => RotateAsync(KeyPress), true, true),
                (nameof(PdfViewerShortcuts.Search), Shortcuts.Search, Text(Labels.Search, TbStrings.PdfViewerSearch),
                    OpenSearchAsync, ShowSearch, true),
                (nameof(PdfViewerShortcuts.Open), Shortcuts.Open, Text(Labels.Open, TbStrings.PdfViewerOpen),
                    ChooseFileAsync, ShowOpen, false),
                (nameof(PdfViewerShortcuts.Download), Shortcuts.Download,
                    Text(Labels.Download, TbStrings.PdfViewerDownload), () => DownloadAsync(KeyPress), ShowDownload,
                    true),
                (nameof(PdfViewerShortcuts.Print), Shortcuts.Print, Text(Labels.Print, TbStrings.PdfViewerPrint),
                    () => PrintAsync(KeyPress), ShowPrint, true),
                (nameof(PdfViewerShortcuts.Draw), Shortcuts.Draw, Text(Labels.Draw, TbStrings.PdfViewerDraw),
                    () => ActiveController.StartKeyboardDrawAsync(), !ReadOnly, true),
                (nameof(PdfViewerShortcuts.DarkPages), Shortcuts.DarkPages,
                    Text(Labels.DarkPages, TbStrings.PdfViewerDarkPages), () => ToggleDarkPagesAsync(KeyPress),
                    ShowPageColors, true),
                (nameof(PdfViewerShortcuts.FullScreen), Shortcuts.FullScreen,
                    Text(Labels.FullScreen, TbStrings.PdfViewerFullScreen), () => ToggleFullScreenAsync(KeyPress),
                    ShowFullScreen && _fullScreenAvailable, false),
            };
            return all.Where(shortcut => shortcut.On && shortcut.Keys is not null).Select(shortcut =>
                (shortcut.Name, shortcut.Keys!, shortcut.Description, shortcut.Run, shortcut.NeedsDocument));
        }
    }

    /// <summary>
    /// Throws for a shortcut a hotkey can't read, or for two actions on one key, naming the properties.
    /// </summary>
    private void CheckShortcuts()
    {
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value, _, _, _) in ActiveShortcuts)
        {
            var chords = TbHotkey.ReadKeys(value) ?? throw new ArgumentException($"{nameof(PdfViewerShortcuts)}.{name} "
                + $"is \"{value}\", which a hotkey can't read. Use a key such as \"Mod+S\" or \"N\", or null to turn it "
                + "off.", nameof(Shortcuts));
            foreach (var chord in chords)
            {
                // Mod is Ctrl on most devices and Meta on Apple ones, so it shares a press with both.
                string[] presses = chord.StartsWith("Mod+", StringComparison.Ordinal)
                    ? [chord, .. TbHotkey.ReadKeys($"Ctrl{chord[3..]} Meta{chord[3..]}")!] : [chord];
                foreach (var press in presses)
                {
                    if (keys.TryGetValue(press, out var other) && other != name)
                    {
                        throw new ArgumentException($"{nameof(PdfViewerShortcuts)}.{name} and {other} both use "
                            + $"\"{chord}\". Give each its own key, or set one to null.", nameof(Shortcuts));
                    }
                    keys[press] = name;
                }
            }
        }
    }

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
            var changed = RaiseAsync(OnSelectionChanged,
                new SelectionChangedArgs(notification.Sequence, origin, primaryId, count));
            // A selection the application's code made before a newer SelectedRegionId isn't written back to it.
            if (origin == ChangeOrigin.Api
                && (_selectionWaiting || notification.Sequence < _appliedSelectionSequence))
            {
                selectionHandled = changed;
            }
            else if (origin == ChangeOrigin.Api && _selectionsInFlight > 0)
            {
                _reportInFlight = (notification.Sequence, primaryId);
                selectionHandled = changed;
            }
            else
            {
                _reportInFlight = null;
                _reportedWhileWaiting = true;
                selectionHandled = Task.WhenAll(RaiseAsync(SelectedRegionIdChanged, primaryId), changed);
            }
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
        // The password may have come from the app's own code rather than the prompt.
        _passwordPrompt = null;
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
        await SearchAgainAsync();
    }

    internal async Task HandlePageChangedAsync(PageChangedArgs args)
    {
        // A new document reports the page it opens on, which isn't a change of page.
        if (args.Page != ActiveController.CurrentPage)
        {
            Telemetry.Used(TelemetryName, "page");
        }
        ActiveController.SetState(ActiveController.PageCount, args.Page);
        if (_outlineSelection.Count > 0 && args.Page != _outlinePage)
        {
            _outlineSelection = [];
        }
        await OnPageChanged.InvokeAsync(args.Page);
        StateHasChanged();
    }

    internal async Task HandleSearchChangedAsync(PdfSearchResult result)
    {
        ActiveController.SetSearchResult(result);
        var matches = (ActiveController.Searches, result.Query, result.Total);
        var moved = matches == _listedMatches;
        _listedMatches = matches;
        await OnSearchChanged.InvokeAsync(result);
        StateHasChanged();
        // A new search's list opens at its current match by itself. The reference outlives a list that's gone.
        if (moved && result.Index > 0 && ResultsShow && _matchList is not null)
        {
            await _matchList.ScrollToAsync(result.Index - 1);
        }
    }

    internal async Task HandleErrorAsync(PdfError error)
    {
        if (error.DocumentClosed)
        {
            _passwordPrompt = null;
            _properties = null;
            _openFailed = true;
            ActiveController.SetState(0, 0);
            var code = JsonSerializer.Serialize(error.Code).Trim('"');
            _load?.FailedWithCode(code);
            _load = null;
            Telemetry.FailedWithCode(TelemetryName, "load", code);
            if (_openedSource is not null)
            {
                Services.GetService<ILogger<TbPdfViewer>>()?.DocumentNotOpened(_openedSource.LogName, code);
            }
            await ActiveController.AnnounceAsync(OpenFailedText);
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
        // A color report already on its way mustn't reach a controller that has let go of this viewer.
        _attachedController = null;
        if (_backend is not null)
        {
            await _backend.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }
}

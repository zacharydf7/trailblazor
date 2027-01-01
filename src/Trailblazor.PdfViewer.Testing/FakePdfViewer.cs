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
/// <c>AddFakePdfViewer()</c> returns the one for a test's only viewer, and <see cref="FakePdfViewers.All"/> has one
/// for each viewer on a page with several.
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
public sealed class FakePdfViewer
{
    private readonly Func<FakeViewerBackend> _findBackend;
    private readonly Func<FakeViewerSettings> _findSettings;

    internal FakePdfViewer(Func<FakeViewerBackend> findBackend, Func<FakeViewerSettings> findSettings) =>
        (_findBackend, _findSettings) = (findBackend, findSettings);

    internal FakeViewerBackend Backend => _findBackend();

    private FakeViewerSettings Settings => _findSettings();

    /// <summary>The options the component sent, from <see cref="TbPdfViewer.Options"/> or its defaults.</summary>
    public PdfViewerOptions Options => Backend.Options;

    /// <summary>The source the component asked for, or null when it closed the document or never set one.</summary>
    public PdfSource? Source => Backend.Source;

    /// <summary>
    /// Whether the component has sent a source that <see cref="LoadDocumentAsync"/> or
    /// <see cref="FailDocumentAsync"/> hasn't answered yet.
    /// </summary>
    public bool IsOpening => Backend.IsOpening;

    /// <summary>Whether a document has opened and hasn't been closed since.</summary>
    public bool IsDocumentOpen => Backend.IsDocumentOpen;

    /// <summary>The open document's number of pages, or 0 when none is open.</summary>
    public int PageCount => Backend.PageCount;

    /// <summary>The current page, or 0 when no document is open.</summary>
    public int CurrentPage => Backend.CurrentPage;

    /// <summary>The layout the component asked for.</summary>
    public PdfLayout Layout => Backend.Layout;

    /// <summary>The spread asked for, by <see cref="TbPdfViewer.Spread"/> or the toolbar's menu.</summary>
    public PdfSpread Spread => Backend.Spread;

    /// <summary>The colors asked for, by <see cref="TbPdfViewer.PageColors"/> or the toolbar's button.</summary>
    public PdfPageColors PageColors => Backend.PageColors;

    /// <summary>Whether the pages show as light text on dark paper. With <see cref="PdfPageColors.Theme"/>, that's
    /// once <see cref="SetDarkThemeAsync"/> has made the theme dark.</summary>
    public bool PagesAreDark => Backend.PagesAreDark;

    /// <summary>How regions are drawn where their own style leaves something out.</summary>
    public PdfRegionStyle? RegionStyle => Backend.RegionStyle;

    /// <summary>Makes the page around the viewer dark or light, as the app's theme does in a browser.</summary>
    public Task SetDarkThemeAsync(bool dark) => Backend.SetDarkThemeAsync(dark);

    /// <summary>Gives dark pages other dark colors, as an app does with <c>--tb-pdf-dark-paper</c> or
    /// <c>--tb-pdf-dark-text</c>, which raises <see cref="PdfViewerController.PagesRecolored"/>. Does nothing while the
    /// pages show the document's own colors.</summary>
    public Task ChangeDarkColorsAsync() => Backend.ChangeDarkColorsAsync();

    /// <summary>
    /// The pages the viewer has an element for: every page in the continuous layout, and in the single-page layout only
    /// the current page, with the one beside it in a spread. Empty while no document is open.
    /// </summary>
    public IReadOnlyList<FakePdfPage> Pages => Backend.Pages;

    /// <summary>
    /// The zoom a fit mode works out to, since the fake has no viewer size to fit the page to. 1 unless a test sets
    /// another. A change is reported with the next zoom or the next document that opens.
    /// </summary>
    public double FitZoom { get => Settings.FitZoom; set => Settings.FitZoom = value; }

    /// <summary>
    /// The outline <see cref="PdfViewerController.GetOutlineAsync"/> gives while a document is open, empty unless a test
    /// sets one.
    /// </summary>
    public IReadOnlyList<PdfOutlineItem> Outline { get => Settings.Outline; set => Settings.Outline = value; }

    /// <summary>
    /// What <see cref="PdfViewerController.GetPropertiesAsync"/> and the properties dialog say about the open document.
    /// Each property is null unless a test sets it.
    /// </summary>
    public PdfDocumentProperties Properties { get => Settings.Properties; set => Settings.Properties = value; }

    /// <summary>
    /// The files attached to the open document, which <see cref="PdfViewerController.GetAttachmentsAsync"/> and the side
    /// panel list. Empty unless a test sets some.
    /// </summary>
    public IReadOnlyList<PdfAttachment> Attachments
    {
        get => Settings.Attachments;
        set => Settings.Attachments = value;
    }

    /// <summary>
    /// The bytes <see cref="PdfViewerController.CopyAttachmentToAsync"/> copies, by attachment ID. An attachment with
    /// none here is an empty file.
    /// </summary>
    public IReadOnlyDictionary<string, byte[]> AttachmentBytes
    {
        get => Settings.AttachmentBytes;
        set => Settings.AttachmentBytes = value;
    }

    /// <summary>
    /// The open document's layers as they show now, which <see cref="PdfViewerController.GetLayersAsync"/> and the side
    /// panel list. Empty unless a test sets those the document has, each shown or hidden as the document opens. Some
    /// documents let only one of a set of layers show at a time. The fake doesn't know that, so showing one never hides
    /// another.
    /// </summary>
    public IReadOnlyList<PdfLayer> Layers { get => Backend.Layers; set => Settings.Layers = value; }

    /// <summary>Whether the viewer fills the screen.</summary>
    public bool IsFullScreen => Backend.IsFullScreen;

    /// <summary>
    /// Whether the browser can fill the screen, which Safari on iPhone can't. True by default. Set it to false before
    /// the viewer renders, since the viewer checks only once, as it starts.
    /// </summary>
    public bool FullScreenAvailable
    {
        get => Settings.FullScreenAvailable;
        set => Settings.FullScreenAvailable = value;
    }

    /// <summary>The size of every page, in the coordinates regions use. US Letter unless a test sets another.</summary>
    public double PageWidth { get => Settings.PageWidth; set => Settings.PageWidth = value; }

    /// <inheritdoc cref="PageWidth"/>
    public double PageHeight { get => Settings.PageHeight; set => Settings.PageHeight = value; }

    /// <summary>
    /// The bytes <see cref="PdfViewerController.CopyDocumentToAsync"/> copies while a document is open.
    /// </summary>
    public byte[] DocumentBytes { get => Settings.DocumentBytes; set => Settings.DocumentBytes = value; }

    /// <summary>
    /// The text of each page, in page order, which searches match. A page past the end of the list has no text. Join
    /// lines with a line break, as the browser joins the runs of text it extracts.
    /// </summary>
    public IReadOnlyList<string> PageText { get => Settings.PageText; set => Settings.PageText = value; }

    /// <summary>Where the search stands, or null when there's no search.</summary>
    public PdfSearchResult? SearchResult => Backend.SearchResult;

    /// <summary>Every region, in the order added, decorative ones included.</summary>
    public IReadOnlyList<PdfRegion> Regions => Backend.Regions;

    /// <summary>
    /// The regions the user has drawn that are still waiting on <see cref="TbPdfViewer.OnRegionDrawn"/>.
    /// </summary>
    public IReadOnlyList<PdfRegion> Drafts => Backend.Drafts;

    /// <summary>The selected regions' IDs, in the order selected.</summary>
    public IReadOnlyList<string> SelectedRegionIds => Backend.SelectedRegionIds;

    /// <summary>The tool <see cref="PdfViewerController.SetToolAsync"/> chose last.</summary>
    public PdfTool Tool => Backend.Tool;

    /// <summary>The draw defaults <see cref="PdfViewerController.SetToolAsync"/> sent last, or null for none.</summary>
    public PdfDrawDefaults? DrawDefaults => Backend.DrawDefaults;

    /// <summary>The <see cref="TbPdfViewer.ReadOnly"/> value the component sent.</summary>
    public bool ReadOnly => Backend.ReadOnly;

    /// <summary>The element the component sent as <see cref="TbPdfViewer.KeyboardScope"/>, or null for none.</summary>
    public ElementReference? KeyboardScope => Backend.KeyboardScope;

    /// <summary>
    /// The commands the application sent through the controller, in the order the viewer received them.
    /// </summary>
    public IReadOnlyList<FakePdfCommand> Commands => Backend.Commands;

    /// <summary>Whether the component has disposed the viewer, as it does when it leaves the page.</summary>
    public bool IsDisposed => Backend.IsDisposed;

    /// <summary>
    /// Finishes opening the document the component asked for, as the browser does once it has read it, and completes
    /// when the component has handled that. It opens on the page the component asked for, or the one a page turn
    /// asked for meanwhile.
    /// </summary>
    public Task LoadDocumentAsync(int pageCount = 1) => Backend.LoadDocumentAsync(pageCount);

    /// <summary>Fails the document the component asked for, as the browser does when it can't open it.</summary>
    public Task FailDocumentAsync(PdfErrorCode code = PdfErrorCode.InvalidPdf,
        string message = "The document couldn't be opened.") => Backend.FailDocumentAsync(code, message);

    /// <summary>
    /// Reports an error that leaves the open document as it is, as the browser does when a page fails to load or paint.
    /// </summary>
    public Task ReportErrorAsync(PdfErrorCode code = PdfErrorCode.Render,
        string message = "The page couldn't be painted.") => Backend.ReportErrorAsync(code, message);

    /// <summary>
    /// Draws a rectangle on the current page with the draw tool, and returns the new region's ID. With an
    /// <see cref="TbPdfViewer.OnRegionDrawn"/> handler, the region stays a draft until the handler finishes, and this
    /// completes after that. Unless <see cref="PdfViewerOptions.DrawOverRegions"/> is on, a draw can't start on an
    /// region, because a press there selects it. The fake checks that only for
    /// <see cref="PdfRegionHitArea.Fill"/>, because the band that catches the pointer with
    /// <see cref="PdfRegionHitArea.Border"/> depends on the zoom.
    /// </summary>
    public Task<string> SimulateDrawAsync(PageRect rect) => Backend.SimulateDrawAsync(rect);

    /// <summary>
    /// Clicks a region, which selects it, or empty page area when given null, which clears the selection unless the
    /// viewer is read-only.
    /// </summary>
    public Task SimulateClickAsync(string? id) => Backend.SimulateClickAsync(id);

    /// <summary>
    /// Presses outside the viewer, which clears the selection while
    /// <see cref="PdfViewerOptions.ClearSelectionOnOutsidePress"/> is on and the viewer isn't read-only.
    /// </summary>
    public Task SimulatePressOutsideAsync() => Backend.SimulatePressOutsideAsync();

    /// <summary>
    /// Changes a region's rectangle as the user does with a gesture. <see cref="EditGesture.Move"/> drags the region,
    /// which selects it first. <see cref="EditGesture.Resize"/> drags a handle, which a region has only while it's
    /// the one region selected. <see cref="EditGesture.Nudge"/> holds the move modifier and presses arrow keys, on the
    /// focused region or in <see cref="KeyboardScope"/>. That selects the region unless it's selected already, and
    /// needs keyboard editing on. The rectangle is the one the gesture ends with: on the page, at least one unit each
    /// way, and for a move or nudge the same size as before.
    /// </summary>
    public Task SimulateEditAsync(string id, PageRect rect, EditGesture gesture) =>
        Backend.SimulateEditAsync(id, rect, gesture);

    /// <summary>
    /// Drags a region by a distance in the coordinates regions use, as the locator's <c>DragRegionByAsync</c> does in
    /// the browser. It's <see cref="SimulateEditAsync"/> with <see cref="EditGesture.Move"/> and the region's rectangle
    /// shifted by that distance, stopping at the page's edges as the browser does.
    /// </summary>
    public Task SimulateDragRegionByAsync(string id, double deltaX, double deltaY) =>
        Backend.SimulateDragRegionByAsync(id, deltaX, deltaY);

    /// <summary>
    /// Focuses a region and presses Delete, which needs keyboard editing on. Focusing selects the region only with
    /// <see cref="PdfViewerOptions.SelectOnFocus"/> on, and a locked region isn't deleted. With a
    /// <see cref="TbPdfViewer.OnDeleteRequested"/> handler, the handler decides, and this completes once it has finished.
    /// </summary>
    public Task SimulateDeleteKeyAsync(string id) => Backend.SimulateDeleteKeyAsync(id);

    /// <summary>
    /// Focuses a region and presses Enter, which selects it, locked or not. It works with the draw tool too, even while
    /// <see cref="PdfViewerOptions.DrawOverRegions"/> keeps a click from selecting.
    /// </summary>
    public Task SimulateSelectKeyAsync(string id) => Backend.SimulateSelectKeyAsync(id);

    /// <summary>
    /// Reports a zoom with Ctrl and the wheel or a pinch, as the browser does once the wheel rests or a pinch that
    /// zoomed ends. It only tells the component, which counts it under a <c>TelemetryName</c>, and leaves the fake's
    /// zoom as it is. Throws while <see cref="PdfViewerOptions.WheelZoom"/> is off, since neither the wheel nor a pinch
    /// zooms then.
    /// </summary>
    public Task SimulateWheelZoomAsync() => Backend.SimulateWheelZoomAsync();

    /// <summary>
    /// Presses Escape while the viewer fills the screen, which brings it back to the page. The browser does that
    /// itself, so the component only hears of it. Throws while the viewer doesn't fill the screen.
    /// </summary>
    public Task SimulateLeaveFullScreenAsync() => Backend.SimulateLeaveFullScreenAsync();

    /// <summary>
    /// Asks for the opening document's password, as the browser does for a protected file, and completes when the
    /// component has handled that. Pass true for a password that was wrong. The component answers through
    /// <see cref="PdfViewerController.SubmitPasswordAsync"/> or <see cref="PdfViewerController.CancelPasswordAsync"/>,
    /// which <see cref="Commands"/> records. Throws when the component has no prompt and no
    /// <c>OnPasswordRequired</c> handler, since the browser then fails such a document without asking; simulate that
    /// with <see cref="FailDocumentAsync"/> instead.
    /// </summary>
    public Task SimulatePasswordRequiredAsync(bool incorrect = false) =>
        Backend.SimulatePasswordRequiredAsync(incorrect);

    /// <summary>
    /// Scrolls the continuous layout until a page is the current one, as the user does, which mounts it and the pages
    /// on either side of it. In a spread, the first of the two pages becomes current. Throws in the single-page layout,
    /// where the user turns pages with the toolbar or the application's own controls instead.
    /// </summary>
    public Task SimulateScrollToPageAsync(int page) => Backend.SimulateScrollToPageAsync(page);

    /// <summary>
    /// Completes once the component has handled every notification sent so far, including those that the
    /// application's own changes caused, such as a selection that a removed region ended.
    /// </summary>
    public Task SettleAsync() => Backend.SettleAsync();

    /// <summary>
    /// Holds back the selection and region changes the viewer reports until <see cref="ReleaseChangeReportsAsync"/>,
    /// as a slow connection does, so a test can change the component's parameters before an earlier report arrives.
    /// </summary>
    public void HoldChangeReports() => Backend.HoldChangeReports();

    /// <summary>
    /// Sends the reports <see cref="HoldChangeReports"/> held back, in order, and reports changes at once again.
    /// Completes once the component has handled them.
    /// </summary>
    public Task ReleaseChangeReportsAsync() => Backend.ReleaseChangeReportsAsync();
}

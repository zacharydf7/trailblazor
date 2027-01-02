namespace Trailblazor.PdfViewer;

/// <summary>
/// The words a <see cref="TbPdfViewer"/> shows and says, as whole sentences, since putting a number into a sentence
/// doesn't work in every language. Each one left null uses the app's text for its <see cref="TbStrings"/> key, which
/// Trailblazor's translations cover. Placeholders such as <c>{0}</c> are filled in as each one describes.
/// </summary>
public sealed record PdfViewerLabels
{
    /// <summary>Names the viewer for screen readers, unless the app gives it <c>aria-label</c> or
    /// <c>aria-labelledby</c>. Leave it null for the app's text for <see cref="TbStrings.PdfViewerLabel"/>.</summary>
    public string? Viewer { get; init; }

    /// <summary>Names the toolbar. Leave it null for the app's text for <see cref="TbStrings.PdfViewerToolbar"/>.
    /// </summary>
    public string? Toolbar { get; init; }

    /// <summary>Names the previous-page button. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPreviousPage"/>.</summary>
    public string? PreviousPage { get; init; }

    /// <summary>Names the next-page button. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerNextPage"/>.</summary>
    public string? NextPage { get; init; }

    /// <summary>Names each page and announces a change of page, such as
    /// "Page {0} of {1}": {0} is the page's number and {1} the number of pages. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPageOf"/>.</summary>
    public string? PageOf { get; init; }

    /// <summary>Shown in place of a page that couldn't be loaded or painted, and announced for the current page, such as
    /// "Page {0} couldn't be shown.": {0} is the page's number. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPageFailed"/>.</summary>
    public string? PageFailed { get; init; }

    /// <summary>The button that tries a document or page again after it failed. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerRetry"/>.</summary>
    public string? Retry { get; init; }

    /// <summary>Shown in the toolbar while the viewer hasn't been given a document. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerNoDocument"/>.</summary>
    public string? NoDocument { get; init; }

    /// <summary>Shown in the toolbar while a document opens, and names the progress indicators over the pages
    /// and in the find bar. Leave it null for the app's text for <see cref="TbStrings.PdfViewerLoading"/>.</summary>
    public string? Loading { get; init; }

    /// <summary>Shown in the toolbar and over the pages after a document failed to open, and announced then. Leave it
    /// null for the app's text for <see cref="TbStrings.PdfViewerOpenFailed"/>.</summary>
    public string? OpenFailed { get; init; }

    /// <summary>Names the zoom-out button. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerZoomOut"/>.</summary>
    public string? ZoomOut { get; init; }

    /// <summary>Names the zoom-in button. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerZoomIn"/>.</summary>
    public string? ZoomIn { get; init; }

    /// <summary>The button that fits the page's width to the view. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerFitWidth"/>.</summary>
    public string? FitWidth { get; init; }

    /// <summary>The button that fits the whole page in the view. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerFitPage"/>.</summary>
    public string? FitPage { get; init; }

    /// <summary>Names the button that turns the pages clockwise. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerRotate"/>.</summary>
    public string? Rotate { get; init; }

    /// <summary>Names the button whose menu chooses how many pages show side by side. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerPageView"/>.</summary>
    public string? PageView { get; init; }

    /// <summary>The choice that shows one page across. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerOnePage"/>.</summary>
    public string? OnePage { get; init; }

    /// <summary>The choice that shows pages 1 and 2 side by side, then 3 and 4. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerTwoPages"/>.</summary>
    public string? TwoPages { get; init; }

    /// <summary>The choice that shows page 1 alone, then pages 2 and 3 side by side. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerTwoPagesWithCover"/>.</summary>
    public string? TwoPagesWithCover { get; init; }

    /// <summary>Names the button that shows the pages as light text on dark paper. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDarkPages"/>.</summary>
    public string? DarkPages { get; init; }

    /// <summary>The link to the document on a static or prerendering page. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerOpenDocument"/>.</summary>
    public string? OpenDocument { get; init; }

    /// <summary>Names the list of regions on a page, such as "Regions on page {0}": {0} is the page's number. Leave it
    /// null for the app's text for <see cref="TbStrings.PdfViewerRegions"/>.</summary>
    public string? Regions { get; init; }

    /// <summary>Names a region that has no <see cref="PdfRegion.Label"/>, such as "Region {0} on page {1}": {0} is its
    /// number on its page and {1} the page's number. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerRegion"/>.</summary>
    public string? Region { get; init; }

    /// <summary>Announces where a key moved a region, such as "{0} moved to {1}, {2}": {0} is its name, and {1} and
    /// {2} its new x and y. Leave it null for the app's text for <see cref="TbStrings.PdfViewerRegionMoved"/>.
    /// </summary>
    public string? RegionMoved { get; init; }

    /// <summary>Announces what size a key resized a region to, such as "{0} resized to {1} by {2}": {0} is its name,
    /// and {1} and {2} its new width and height. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerRegionResized"/>.</summary>
    public string? RegionResized { get; init; }

    /// <summary>Announces a search's result and shows it in the find bar, such as "{0} of {1}": {0} is the current
    /// match's position and {1} the number of matches. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerSearchResult"/>.</summary>
    public string? SearchResult { get; init; }

    /// <summary>Announces a search that found nothing, and shows that in the find bar and the side panel's Results tab.
    /// Leave it null for the app's text for <see cref="TbStrings.PdfViewerNoMatches"/>.</summary>
    public string? NoMatches { get; init; }

    /// <summary>Names the toolbar's button that opens the find bar, the bar itself and its field. Leave it null
    /// for the app's text for <see cref="TbStrings.PdfViewerSearch"/>.</summary>
    public string? Search { get; init; }

    /// <summary>Names the find bar's button that goes to the previous match. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPreviousMatch"/>.</summary>
    public string? PreviousMatch { get; init; }

    /// <summary>Names the find bar's button that goes to the next match. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerNextMatch"/>.</summary>
    public string? NextMatch { get; init; }

    /// <summary>Names the find bar's button that makes the search tell capital letters from small ones. Leave it null
    /// for the app's text for <see cref="TbStrings.PdfViewerMatchCase"/>.</summary>
    public string? MatchCase { get; init; }

    /// <summary>Names the find bar's button that finds whole words only. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerWholeWord"/>.</summary>
    public string? WholeWord { get; init; }

    /// <summary>Names the find bar's button that closes it. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerCloseSearch"/>.</summary>
    public string? CloseSearch { get; init; }

    /// <summary>Names the toolbar's page field. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPage"/>.</summary>
    public string? Page { get; init; }

    /// <summary>Follows the page field, such as "of {0}": {0} is the number of pages. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerPageCount"/>.</summary>
    public string? PageCount { get; init; }

    /// <summary>Names the toolbar's zoom menu. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerZoom"/>.</summary>
    public string? Zoom { get; init; }

    /// <summary>Names the button that opens a PDF from the user's device. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerOpen"/>.</summary>
    public string? Open { get; init; }

    /// <summary>Names the button that downloads the document. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDownload"/>.</summary>
    public string? Download { get; init; }

    /// <summary>Names the button that prints the document. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPrint"/>.</summary>
    public string? Print { get; init; }

    /// <summary>Titles the password prompt. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPasswordTitle"/>.</summary>
    public string? PasswordTitle { get; init; }

    /// <summary>Explains the password prompt. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPasswordDescription"/>.</summary>
    public string? PasswordDescription { get; init; }

    /// <summary>Names the password field. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPassword"/>.</summary>
    public string? Password { get; init; }

    /// <summary>Says the password was wrong. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPasswordIncorrect"/>.</summary>
    public string? PasswordIncorrect { get; init; }

    /// <summary>Names the button that tries the password. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPasswordSubmit"/>.</summary>
    public string? PasswordSubmit { get; init; }

    /// <summary>Names the button that gives up the password prompt. Leave it null for the app's text for
    /// <see cref="TbStrings.DialogCancel"/>.</summary>
    public string? PasswordCancel { get; init; }

    /// <summary>Names a link in the document to a web page, such as "Link to {0}": {0} is its address. Leave it null
    /// for the app's text for <see cref="TbStrings.PdfViewerLink"/>.</summary>
    public string? Link { get; init; }

    /// <summary>Names a link in the document to another of its pages, such as "Go to page {0}": {0} is the page's
    /// number. Leave it null for the app's text for <see cref="TbStrings.PdfViewerPageLink"/>.</summary>
    public string? PageLink { get; init; }

    /// <summary>Names the side panel and the toolbar button that shows it. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerSidePanel"/>.</summary>
    public string? SidePanel { get; init; }

    /// <summary>Names the side panel's tab of page thumbnails. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerPages"/>.</summary>
    public string? Pages { get; init; }

    /// <summary>Names the side panel's tab with the document's outline. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerOutline"/>.</summary>
    public string? Outline { get; init; }

    /// <summary>Says the document has no outline. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerNoOutline"/>.</summary>
    public string? NoOutline { get; init; }

    /// <summary>Names a note in the document, such as a sticky note, that has no author. Leave it null for the app's
    /// text for <see cref="TbStrings.PdfViewerNote"/>.</summary>
    public string? Note { get; init; }

    /// <summary>Names a note in the document by its author, such as "Note by {0}": {0} is the author. Leave it null for
    /// the app's text for <see cref="TbStrings.PdfViewerNoteBy"/>.</summary>
    public string? NoteBy { get; init; }

    /// <summary>Describes the shortcut that starts drawing a region from the keyboard. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerDraw"/>.</summary>
    public string? Draw { get; init; }

    /// <summary>Announces drawing a region from the keyboard and its keys, such as "Drawing a region on page {0}. ...":
    /// {0} is the page's number. Leave it null for the app's text for <see cref="TbStrings.PdfViewerKeyboardDraw"/>.
    /// </summary>
    public string? KeyboardDraw { get; init; }

    /// <summary>Names the rectangle being drawn from the keyboard in the announcements of where it moved or what size it
    /// is. Leave it null for the app's text for <see cref="TbStrings.PdfViewerNewRegion"/>.</summary>
    public string? NewRegion { get; init; }

    /// <summary>Announces that drawing a region from the keyboard was canceled. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerKeyboardDrawCanceled"/>.</summary>
    public string? KeyboardDrawCanceled { get; init; }

    /// <summary>Announces that a region drawn from the keyboard was kept. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerKeyboardDrawKept"/>.</summary>
    public string? KeyboardDrawKept { get; init; }

    /// <summary>Announces that a click picked up a region, one of its handles or a rectangle's first corner, to put
    /// down with the next click. Leave it null for the app's text for <see cref="TbStrings.PdfViewerPlacing"/>.
    /// </summary>
    public string? Placing { get; init; }

    /// <summary>Names the button that fills the screen with the viewer. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerFullScreen"/>.</summary>
    public string? FullScreen { get; init; }

    /// <summary>Announces that the viewer fills the screen. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerFullScreenOn"/>.</summary>
    public string? FullScreenOn { get; init; }

    /// <summary>Announces that the viewer no longer fills the screen. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerFullScreenOff"/>.</summary>
    public string? FullScreenOff { get; init; }

    /// <summary>Names the button that shows the document's properties, and titles their dialog. Leave it null for the
    /// app's text for <see cref="TbStrings.PdfViewerProperties"/>.</summary>
    public string? Properties { get; init; }

    /// <summary>Names the document's title in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentTitle"/>.</summary>
    public string? DocumentTitle { get; init; }

    /// <summary>Names the document's author in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentAuthor"/>.</summary>
    public string? DocumentAuthor { get; init; }

    /// <summary>Names the document's subject in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentSubject"/>.</summary>
    public string? DocumentSubject { get; init; }

    /// <summary>Names the document's keywords in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentKeywords"/>.</summary>
    public string? DocumentKeywords { get; init; }

    /// <summary>Names the document's creation date in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentCreated"/>.</summary>
    public string? DocumentCreated { get; init; }

    /// <summary>Names the date of the document's last change in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentModified"/>.</summary>
    public string? DocumentModified { get; init; }

    /// <summary>Names the program the document was written in, in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentCreator"/>.</summary>
    public string? DocumentCreator { get; init; }

    /// <summary>Names, in the document's properties, the program that made the PDF. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentProducer"/>.</summary>
    public string? DocumentProducer { get; init; }

    /// <summary>Names the document's PDF version in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentPdfVersion"/>.</summary>
    public string? DocumentPdfVersion { get; init; }

    /// <summary>Names the document's page count in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentPageCount"/>.</summary>
    public string? DocumentPageCount { get; init; }

    /// <summary>Names the size of the document's file in its properties. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerDocumentFileSize"/>.</summary>
    public string? DocumentFileSize { get; init; }

    /// <summary>Names the side panel's tab with the files attached to the document. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerAttachments"/>.</summary>
    public string? Attachments { get; init; }

    /// <summary>Names the side panel's tab with the document's layers. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerLayers"/>.</summary>
    public string? Layers { get; init; }

    /// <summary>The heading over layers that the document leaves out of its own list. Leave it null for the app's text
    /// for <see cref="TbStrings.PdfViewerOtherLayers"/>.</summary>
    public string? OtherLayers { get; init; }

    /// <summary>The button that puts the layers back to how the document has them. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerResetLayers"/>.</summary>
    public string? ResetLayers { get; init; }

    /// <summary>Announced once that button has done so. Leave it null for the app's text for
    /// <see cref="TbStrings.PdfViewerLayersReset"/>.</summary>
    public string? LayersReset { get; init; }

    /// <summary>Names the side panel's tab that lists a search's matches, and the find bar's button that opens it.
    /// Leave it null for the app's text for <see cref="TbStrings.PdfViewerResults"/>.</summary>
    public string? Results { get; init; }

    /// <summary>Names the button that downloads a file attached to the document, such as "Download {0}": {0} is the
    /// file's name. Leave it null for the app's text for <see cref="TbStrings.PdfViewerDownloadAttachment"/>.</summary>
    public string? DownloadAttachment { get; init; }
}

/// <summary>The words the viewer's script shows and says, each resolved from the labels or the app's text.</summary>
internal sealed record ViewerLabelTexts(string Viewer, string Page, string PageFailed, string Retry, string Regions,
    string Region, string RegionMoved, string RegionResized, string SearchResult, string NoMatches, string Link,
    string PageLink, string Note, string NoteBy, string KeyboardDraw, string NewRegion, string KeyboardDrawCanceled,
    string KeyboardDrawKept, string Placing, string FullScreenOn, string FullScreenOff);

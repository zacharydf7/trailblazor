using Microsoft.Playwright;

namespace Trailblazor.PdfViewer.Testing.Playwright;

/// <summary>Playwright locator helpers for pages that contain a PDF viewer.</summary>
public static class LocatorExtensions
{
    /// <summary>
    /// Leaves out matches in any PDF viewer's pages. A viewer puts the document's text in the DOM as its text layer,
    /// so <c>GetByText</c> can otherwise find the PDF's words instead of the application's. The viewer's toolbar and
    /// side panel aren't left out, so an outline entry or a search result can still match.
    /// </summary>
    public static ILocator OutsideViewers(this ILocator locator) =>
        locator.Locator("xpath=self::*[not(ancestor-or-self::tb-pdf-viewer)]");
}

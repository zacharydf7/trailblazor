using System.Reflection;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.PdfViewer.Testing.Playwright;

namespace Trailblazor.PdfViewer.Tests;

// The bUnit fake and the Playwright locator drive the same viewer, so a gesture or read one kit gains needs its twin in
// the other, or a reason it has none. nameof keeps the lists to members that exist, and the contract scenarios check
// that the twins behave alike.
public class KitParityTests
{
    private const string OnTheHost = "the browser shows it on Host, in the test contract's attributes";
    private const string FromTheComponent = "it's what the component sent, which a Playwright test sees in the page";
    private const string BrowserDoes = "the real browser does it, as a test that opens a real document shows";
    private const string FakeIsSettled = "the fake has changed by the time a call returns, so there's nothing to wait for";
    private const string RealPixels = "it measures what the browser drew, which the fake doesn't draw";

    // Each fake member and its locator twin.
    private static readonly Dictionary<string, string> Twins = new()
    {
        [nameof(FakePdfViewer.SimulateDrawAsync)] = nameof(TbPdfViewerLocator.DrawAsync),
        [nameof(FakePdfViewer.SimulateClickAsync)] = nameof(TbPdfViewerLocator.ClickRegionAsync),
        [nameof(FakePdfViewer.SimulateDragRegionByAsync)] = nameof(TbPdfViewerLocator.DragRegionByAsync),
        [nameof(FakePdfViewer.SimulateEditAsync)] = nameof(TbPdfViewerLocator.ResizeRegionAsync),
        [nameof(FakePdfViewer.SimulateDeleteKeyAsync)] = nameof(TbPdfViewerLocator.PressDeleteKeyAsync),
        [nameof(FakePdfViewer.SimulateSelectKeyAsync)] = nameof(TbPdfViewerLocator.PressSelectKeyAsync),
        [nameof(FakePdfViewer.SimulateScrollToPageAsync)] = nameof(TbPdfViewerLocator.ScrollToPageAsync),
        [nameof(FakePdfViewer.Regions)] = nameof(TbPdfViewerLocator.Regions),
        [nameof(FakePdfViewer.Drafts)] = nameof(TbPdfViewerLocator.Drafts),
        [nameof(FakePdfViewer.SelectedRegionIds)] = nameof(TbPdfViewerLocator.Selected),
        [nameof(FakePdfViewer.SearchResult)] = nameof(TbPdfViewerLocator.SearchResultAsync),
        [nameof(FakePdfViewer.Pages)] = nameof(TbPdfViewerLocator.Page),
        [nameof(FakePdfViewer.PageText)] = nameof(TbPdfViewerLocator.TextRectAsync),
    };

    // Fake members with no locator twin, and why.
    private static readonly Dictionary<string, string> FakeOnly = new()
    {
        [nameof(FakePdfViewer.Commands)] = FromTheComponent,
        [nameof(FakePdfViewer.Source)] = FromTheComponent,
        [nameof(FakePdfViewer.Options)] = FromTheComponent,
        [nameof(FakePdfViewer.Layout)] = OnTheHost,
        [nameof(FakePdfViewer.Spread)] = OnTheHost,
        [nameof(FakePdfViewer.PageColors)] = FromTheComponent,
        [nameof(FakePdfViewer.PagesAreDark)] = OnTheHost,
        [nameof(FakePdfViewer.RegionStyle)] = FromTheComponent,
        [nameof(FakePdfViewer.SetDarkThemeAsync)] = "the app's own theme switch, or its color scheme, does it",
        [nameof(FakePdfViewer.ChangeDarkColorsAsync)] = "the app's own styles do it",
        [nameof(FakePdfViewer.Tool)] = FromTheComponent,
        [nameof(FakePdfViewer.ReadOnly)] = OnTheHost,
        [nameof(FakePdfViewer.DrawDefaults)] = FromTheComponent,
        [nameof(FakePdfViewer.KeyboardScope)] = FromTheComponent,
        [nameof(FakePdfViewer.IsDisposed)] = "a disposed viewer leaves the page, where a locator finds nothing",
        [nameof(FakePdfViewer.IsOpening)] = OnTheHost,
        [nameof(FakePdfViewer.IsDocumentOpen)] = OnTheHost,
        [nameof(FakePdfViewer.PageCount)] = OnTheHost,
        [nameof(FakePdfViewer.CurrentPage)] = OnTheHost,
        [nameof(FakePdfViewer.LoadDocumentAsync)] = BrowserDoes,
        [nameof(FakePdfViewer.FailDocumentAsync)] = BrowserDoes,
        [nameof(FakePdfViewer.ReportErrorAsync)] = BrowserDoes,
        [nameof(FakePdfViewer.SimulatePasswordRequiredAsync)] = BrowserDoes,
        [nameof(FakePdfViewer.FitZoom)] = "the browser works it out from the viewer's size",
        [nameof(FakePdfViewer.PageWidth)] = "the browser reads it from the document",
        [nameof(FakePdfViewer.PageHeight)] = "the browser reads it from the document",
        [nameof(FakePdfViewer.DocumentBytes)] = "the browser reads them from the document",
        [nameof(FakePdfViewer.Outline)] = "the browser reads it from the document",
        [nameof(FakePdfViewer.Properties)] = "the browser reads them from the document",
        [nameof(FakePdfViewer.Attachments)] = "the browser reads them from the document",
        [nameof(FakePdfViewer.AttachmentBytes)] = "the browser reads them from the document",
        [nameof(FakePdfViewer.Layers)] = "the browser reads them from the document",
        [nameof(FakePdfViewer.IsFullScreen)] = OnTheHost,
        [nameof(FakePdfViewer.FullScreenAvailable)] = "the browser says",
        [nameof(FakePdfViewer.SimulateLeaveFullScreenAsync)] = "the viewer's own button does it too",
        [nameof(FakePdfViewer.SimulatePressOutsideAsync)] = "an ordinary click elsewhere on the page does it",
        [nameof(FakePdfViewer.SimulateWheelZoomAsync)] = "Playwright's own mouse wheel, with Ctrl held, does it",
        [nameof(FakePdfViewer.SettleAsync)] = "a Playwright test waits for what it expects to see",
        [nameof(FakePdfViewer.HoldChangeReports)] =
            "a real browser's reports already arrive late; the fake's come at once",
        [nameof(FakePdfViewer.ReleaseChangeReportsAsync)] =
            "the twin of HoldChangeReports, which has no Playwright twin",
    };

    // Locator members with no fake twin, and why.
    private static readonly Dictionary<string, string> LocatorOnly = new()
    {
        [nameof(TbPdfViewerLocator.Host)] = "a bUnit test finds the component's element in its markup",
        [nameof(TbPdfViewerLocator.Region)] = "the fake's Regions list has each region",
        [nameof(TbPdfViewerLocator.DecorativeRegions)] = "the fake's Regions list has them, with Decorative set",
        [nameof(TbPdfViewerLocator.Matches)] = "the fake's SearchResult says what matched",
        [nameof(TbPdfViewerLocator.CurrentMatch)] = "the fake's SearchResult says which match is current",
        [nameof(TbPdfViewerLocator.PageRectAsync)] = "the fake's Regions list has each region's rectangle",
        [nameof(TbPdfViewerLocator.WaitForReadyAsync)] = FakeIsSettled,
        [nameof(TbPdfViewerLocator.WaitForToolAsync)] = FakeIsSettled,
        [nameof(TbPdfViewerLocator.WaitForPointerTargetAsync)] = RealPixels,
        [nameof(TbPdfViewerLocator.RunAndWaitForChangeAsync)] = FakeIsSettled,
        [nameof(TbPdfViewerLocator.RunAndWaitForSearchAsync)] = FakeIsSettled,
    };

    [Fact]
    public void FakeMembers_ShouldEachHaveATwinOrAReason_WhenTheKitIsScanned()
    {
        var unlisted = Members(typeof(FakePdfViewer)).Where(name => !Twins.ContainsKey(name) && !FakeOnly.ContainsKey(name));

        Assert.Empty(unlisted);
    }

    [Fact]
    public void LocatorMembers_ShouldEachHaveATwinOrAReason_WhenTheKitIsScanned()
    {
        var unlisted = Members(typeof(TbPdfViewerLocator))
            .Where(name => !Twins.ContainsValue(name) && !LocatorOnly.ContainsKey(name));

        Assert.Empty(unlisted);
    }

    private static IEnumerable<string> Members(Type type) => type
        .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(member => member is PropertyInfo || member is MethodInfo { IsSpecialName: false })
        .Select(member => member.Name).Distinct();
}

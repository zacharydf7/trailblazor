using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.PdfViewer.Contract;
using Trailblazor.PdfViewer.TestHost.Components;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>
/// Runs the test host's contract scenarios with the fake viewer. Trailblazor.PdfViewer.BrowserTests runs the same
/// scenarios in a browser.
/// </summary>
public class ViewerContractTests : BunitContext, IViewerDriver
{
    private readonly FakePdfViewers _viewers;
    private IRenderedComponent<Home> _home = default!;
    private PdfLayout _layout;

    public ViewerContractTests()
    {
        this.AddTrailblazor();
        _viewers = Services.AddFakePdfViewers();
    }

    private FakePdfViewer Viewer => _viewers.Viewer;

    [Theory]
    [MemberData(nameof(ViewerContract.Cases), MemberType = typeof(ViewerContract))]
    public Task Scenario_ShouldPlayOutAsInBrowser_WhenRunWithFakeViewer(string scenario, PdfLayout layout)
    {
        _layout = layout;
        return ViewerContract.RunAsync(scenario, this);
    }

    async Task IViewerDriver.OpenAsync(string options)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(
            $"/?doc=documents/letter.pdf&{ViewerContract.LayoutOption(_layout)}&{options}");
        _home = Render<Home>();
        Viewer.PageText = ["Page 1 sample text", "Page 2 sample text", "Page 3 sample text"];
        await Viewer.LoadDocumentAsync(pageCount: 3);
        Assert.Equal(_layout, Viewer.Layout);
    }

    Task IViewerDriver.ClickAsync(string testId) =>
        _home.Find($"[data-testid='{testId}']").ClickAsync(new MouseEventArgs());

    Task IViewerDriver.WaitForToolAsync(PdfTool tool, string? kind)
    {
        _home.WaitForAssertion(() =>
        {
            Assert.Equal(tool, Viewer.Tool);
            if (kind is not null)
            {
                Assert.Equal(kind, Viewer.DrawDefaults?.Kind);
            }
        });
        return Task.CompletedTask;
    }

    /// <summary>
    /// When the test host decides on drawn regions, the draw stays unfinished until its dialog closes, so this returns
    /// as soon as the draft appears.
    /// </summary>
    async Task<string> IViewerDriver.DrawAsync(PageRect rect)
    {
        var drawing = Viewer.SimulateDrawAsync(rect);
        _home.WaitForAssertion(() => Assert.True(drawing.IsCompleted || Viewer.Drafts.Count > 0));
        return drawing.IsCompleted ? await drawing : Viewer.Drafts[^1].Id;
    }

    Task IViewerDriver.DragRegionByAsync(string id, double deltaX, double deltaY)
    {
        var rect = Viewer.Regions.Single(region => region.Id == id).Rect;
        return Viewer.SimulateEditAsync(id, rect with { X = rect.X + deltaX, Y = rect.Y + deltaY }, EditGesture.Move);
    }

    Task IViewerDriver.ClickRegionAsync(string id) => Viewer.SimulateClickAsync(id);

    Task IViewerDriver.ClickEmptyPageAsync() => Viewer.SimulateClickAsync(null);

    Task IViewerDriver.PressDeleteAsync(string id) => Viewer.SimulateDeleteKeyAsync(id);

    /// <summary>Compares the text with whitespace collapsed and trimmed, as Playwright's text assertions do.</summary>
    Task IViewerDriver.ExpectTextAsync(string testId, string text)
    {
        _home.WaitForAssertion(() => Assert.Equal(text,
            string.Join(' ', _home.Find($"[data-testid='{testId}']").TextContent.Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries))));
        return Task.CompletedTask;
    }

    Task IViewerDriver.ExpectCountsAsync(int regions, int drafts)
    {
        _home.WaitForAssertion(() => Assert.Equal((regions, drafts), (Viewer.Regions.Count, Viewer.Drafts.Count)));
        return Task.CompletedTask;
    }
}

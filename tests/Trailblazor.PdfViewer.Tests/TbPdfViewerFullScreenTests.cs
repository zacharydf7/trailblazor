using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerFullScreenTests : BunitContext
{
    public TbPdfViewerFullScreenTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private static IElement? Button(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("button").SingleOrDefault(button => button.GetAttribute("aria-label") == "Full screen");

    private static Task PressAsync(IRenderedComponent<TbPdfViewer> viewer) =>
        Button(viewer)!.ClickAsync(new MouseEventArgs());

    [Fact]
    public async Task FullScreenButton_ShouldFillTheScreenAndBringItBack_WhenPressedWithOrWithoutADocument()
    {
        var reported = new List<bool>();
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnFullScreenChanged, (bool on) => reported.Add(on)));
        var before = Button(viewer)!.GetAttribute("aria-pressed");

        await PressAsync(viewer);
        var (filled, pressed) = (Viewer.IsFullScreen, Button(viewer)!.GetAttribute("aria-pressed"));
        await PressAsync(viewer);

        Assert.Equal(("false", true, "true"), (before, filled, pressed));
        Assert.False(Viewer.IsFullScreen);
        Assert.Equal("false", Button(viewer)!.GetAttribute("aria-pressed"));
        Assert.Equal([true, false], reported);
    }

    [Fact]
    public async Task FullScreenButton_ShouldNotBePressed_WhenTheUserLeavesWithEscape()
    {
        var reported = new List<bool>();
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnFullScreenChanged, (bool on) => reported.Add(on)));
        await PressAsync(viewer);

        await Viewer.SimulateLeaveFullScreenAsync();

        Assert.Equal("false", Button(viewer)!.GetAttribute("aria-pressed"));
        Assert.Equal([true, false], reported);
        await Assert.ThrowsAsync<InvalidOperationException>(Viewer.SimulateLeaveFullScreenAsync);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Viewer_ShouldOfferNeitherTheButtonNorTheShortcut_WhenFullScreenIsOffOrTheBrowserHasNone(bool shown,
        bool available)
    {
        Viewer.FullScreenAvailable = available;

        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.ShowFullScreen, shown)
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { FullScreen = "F" }));

        Assert.Null(Button(viewer));
        Assert.Throws<InvalidOperationException>(() => viewer.Tb().Hotkey("F").Element);
    }

    [Fact]
    public async Task Shortcut_ShouldFillTheScreen_WhenItHasAKey()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Shortcuts,
            PdfViewerShortcuts.Default with { FullScreen = "F" }));

        await viewer.Tb().Hotkey("F").PressAsync();

        Assert.True(Viewer.IsFullScreen);
    }

    [Fact]
    public async Task Controller_ShouldFollowFullScreenAndHandItOver_WhenTheViewerSwapsIt()
    {
        var (first, second) = (new PdfViewerController(), new PdfViewerController());
        var states = new List<bool>();
        first.StateChanged += () => states.Add(first.IsFullScreen);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, first));

        await viewer.InvokeAsync(() => first.SetFullScreenAsync(true));
        viewer.Render(parameters => parameters.Add(component => component.Controller, second));

        Assert.Equal([true, false], states);
        Assert.Equal((false, true), (first.IsFullScreen, second.IsFullScreen));
        Assert.Equal("true", Button(viewer)!.GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task SetFullScreenAsync_ShouldReportAFailedCommand_WhenTheBrowserHasNoFullScreen()
    {
        PdfError? error = null;
        var controller = new PdfViewerController();
        Viewer.FullScreenAvailable = false;
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.OnError, (PdfError reported) => error = reported));

        await viewer.InvokeAsync(() => controller.SetFullScreenAsync(true));

        Assert.Equal(PdfErrorCode.Command, error?.Code);
        Assert.False(controller.IsFullScreen);
    }
}

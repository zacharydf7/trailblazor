using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerToolbarTests : BunitContext
{
    public TbPdfViewerToolbarTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private IRenderedComponent<TbPdfViewer> RenderViewer(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null) =>
        Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Source, "/a.pdf");
            more?.Invoke(parameters);
        });

    private static IElement? Button(IRenderedComponent<TbPdfViewer> viewer, string name) =>
        viewer.FindAll("button").SingleOrDefault(button => button.GetAttribute("aria-label") == name);

    private static bool HasHotkey(IRenderedComponent<TbPdfViewer> viewer, string keys)
    {
        try
        {
            _ = viewer.Tb().Hotkey(keys).Element;
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    [Fact]
    public async Task Toolbar_ShouldOfferDownloadButNotOpen_WhenCalled()
    {
        var viewer = RenderViewer();
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.NotNull(Button(viewer, "Download"));
        Assert.True(HasHotkey(viewer, "Mod+S"));
        Assert.Null(Button(viewer, "Open a PDF"));
        Assert.False(HasHotkey(viewer, "Mod+O"));
        Assert.Empty(viewer.FindAll("[data-part=open-input]"));
    }

    [Fact]
    public void DownloadButton_ShouldBeDisabled_WhenNoDocumentIsOpen()
    {
        var viewer = RenderViewer();

        Assert.True(Button(viewer, "Download")!.HasAttribute("disabled"));
    }

    [Fact]
    public async Task Toolbar_ShouldLeaveOutDownload_WhenShowDownloadIsOff()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowDownload, false));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Null(Button(viewer, "Download"));
        Assert.False(HasHotkey(viewer, "Mod+S"));
    }

    [Fact]
    public async Task DownloadButton_ShouldDownloadTheDocument_WhenClicked()
    {
        var viewer = RenderViewer();
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await Button(viewer, "Download")!.ClickAsync(new MouseEventArgs());
        await viewer.Tb().Hotkey("Mod+S").PressAsync();

        Assert.Equal(2, Viewer.Commands.Count(command => command.Name == nameof(PdfViewerController.DownloadAsync)));
    }

    [Fact]
    public async Task OpenButton_ShouldOpenTheFilePicker_WhenShowOpenIsOn()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowOpen, true));

        await Button(viewer, "Open a PDF")!.ClickAsync(new MouseEventArgs());
        await viewer.Tb().Hotkey("Mod+O").PressAsync();

        Assert.Equal(2, Viewer.Commands.Count(command => command.Name == "ChooseFile"));
        Assert.Single(viewer.FindAll("input[type=file][data-part=open-input]"));
    }

    [Fact]
    public async Task OpenInput_ShouldShowTheChosenFileUntilSourceChanges_WhenAFileIsChosen()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowOpen, true));

        await viewer.Find("[data-part=open-input]").TriggerEventAsync("onchange", new ChangeEventArgs());
        var chosen = Viewer.Source;
        viewer.Render(parameters => parameters.Add(component => component.ShowDownload, false));
        var afterOtherChange = Viewer.Source;
        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.NotEqual((PdfSource?)"/a.pdf", chosen);
        Assert.Same(chosen, afterOtherChange);
        Assert.Equal((PdfSource?)"/b.pdf", Viewer.Source);
    }

    [Fact]
    public void Shortcuts_ShouldThrowNamingTheShortcut_WhenAKeyIsUnreadable()
    {
        var error = Assert.Throws<ArgumentException>(() => RenderViewer(parameters => parameters
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { Rotate = "Mod+" })));

        Assert.Contains("PdfViewerShortcuts.Rotate", error.Message);
        Assert.Equal("Shortcuts", error.ParamName);
    }

    [Fact]
    public void Shortcuts_ShouldThrowNamingBoth_WhenTwoShareAKey()
    {
        var error = Assert.Throws<ArgumentException>(() => RenderViewer(parameters => parameters
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { Rotate = "mod+s" })));

        Assert.Contains("Download", error.Message);
        Assert.Contains("Rotate", error.Message);
    }

    [Fact]
    public void Shortcuts_ShouldAllowAKeyOfAFeatureThatIsOff_WhenGivenItForAnother()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowDownload, false)
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { Rotate = "Mod+S" }));

        Assert.True(HasHotkey(viewer, "Mod+S"));
    }

    [Fact]
    public void Shortcuts_ShouldTurnOneOff_WhenSetToNull()
    {
        var viewer = RenderViewer(parameters => parameters
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { NextPage = null }));

        Assert.False(HasHotkey(viewer, "N"));
        Assert.True(HasHotkey(viewer, "P"));
    }

    [Fact]
    public async Task PageShortcuts_ShouldTurnThePage_WhenPressed()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await viewer.Tb().Hotkey("N").PressAsync();
        await viewer.Tb().Hotkey("N").PressAsync();
        var forward = controller.CurrentPage;
        await viewer.Tb().Hotkey("P").PressAsync();

        Assert.Equal((3, 2), (forward, controller.CurrentPage));
    }

    [Fact]
    public async Task DrawShortcut_ShouldStartDrawingFromTheKeyboard_WhenTheDrawToolIsChosen()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync();
        await controller.SetToolAsync(PdfTool.DrawRectangle);

        await viewer.Tb().Hotkey("D").PressAsync();

        Assert.Equal(nameof(PdfViewerController.StartKeyboardDrawAsync), Viewer.Commands[^1].Name);
    }

    [Fact]
    public async Task StartKeyboardDrawAsync_ShouldStartOnlyWithTheDrawTool_WhenTheViewerCanBeEdited()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync();

        var withSelect = await controller.StartKeyboardDrawAsync();
        await controller.SetToolAsync(PdfTool.DrawRectangle);
        var withDraw = await controller.StartKeyboardDrawAsync();
        viewer.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        var readOnly = await controller.StartKeyboardDrawAsync();

        Assert.Equal((false, true, false), (withSelect, withDraw, readOnly));
        Assert.Empty(viewer.FindAll("[data-part='hotkey'][data-keys='D']"));
    }

    [Fact]
    public void Shortcuts_ShouldWaitForADocument_WhenNoneIsOpen()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowOpen, true));

        Assert.True(viewer.Tb().Hotkey("Mod+S").Element.HasAttribute("data-disabled"));
        Assert.True(viewer.Tb().Hotkey("N").Element.HasAttribute("data-disabled"));
        Assert.False(viewer.Tb().Hotkey("Mod+O").Element.HasAttribute("data-disabled"));
    }

    [Theory]
    [InlineData("Mod+=", 1.0, null)]
    [InlineData("Mod+Plus", 1.0, null)]
    [InlineData("Mod+-", 0.64, null)]
    [InlineData("Mod+\\", 0.8, PdfZoomMode.FitWidth)]
    public async Task ZoomShortcuts_ShouldZoom_WhenPressed(string keys, double zoom, PdfZoomMode? mode)
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        Viewer.FitZoom = 0.8;
        await Viewer.LoadDocumentAsync(pageCount: 1);
        await controller.SetZoomAsync(0.8);

        await viewer.Tb().Hotkey(keys).PressAsync();

        Assert.Equal(zoom, controller.Zoom!.Value, 6);
        Assert.Equal(mode, controller.ZoomMode);
    }

    [Fact]
    public async Task RotateShortcut_ShouldTurnThePagesClockwise_WhenPressed()
    {
        var viewer = RenderViewer();
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await viewer.Tb().Hotkey("Mod+]").PressAsync();

        Assert.Equal(nameof(PdfViewerController.RotateByAsync), Viewer.Commands[^1].Name);
        Assert.Equal([90], Viewer.Commands[^1].Arguments);
    }

    [Fact]
    public async Task DownloadButton_ShouldUseTheFileName_WhenGivenOne()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.DownloadFileName, "trail.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await Button(viewer, "Download")!.ClickAsync(new MouseEventArgs());

        Assert.Equal(["trail.pdf"], Viewer.Commands[^1].Arguments);
    }

    [Fact]
    public async Task DownloadButton_ShouldKeepTheOpenedFilesName_WhenAFileIsChosen()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowOpen, true)
            .Add(component => component.DownloadFileName, "trail.pdf"));
        await viewer.Find("[data-part=open-input]").TriggerEventAsync("onchange", new ChangeEventArgs());
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await Button(viewer, "Download")!.ClickAsync(new MouseEventArgs());

        Assert.Equal([null], Viewer.Commands[^1].Arguments);
    }

    [Fact]
    public void Shortcuts_ShouldThrow_WhenModAndCtrlShareAPress()
    {
        var error = Assert.Throws<ArgumentException>(() => RenderViewer(parameters => parameters
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { Rotate = "Ctrl+S" })));

        Assert.Contains("Download and Rotate", error.Message);
    }

    [Fact]
    public async Task PrintButton_ShouldPrintTheDocument_WhenClicked()
    {
        var viewer = RenderViewer();
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await Button(viewer, "Print")!.ClickAsync(new MouseEventArgs());
        await viewer.Tb().Hotkey("Mod+P").PressAsync();

        Assert.Equal(2, Viewer.Commands.Count(command => command.Name == nameof(PdfViewerController.PrintAsync)));
    }

    [Fact]
    public async Task Toolbar_ShouldLeaveOutPrint_WhenShowPrintIsOff()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowPrint, false));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Null(Button(viewer, "Print"));
        Assert.False(HasHotkey(viewer, "Mod+P"));
    }

    [Fact]
    public void PrintButton_ShouldBeDisabled_WhenNoDocumentIsOpen()
    {
        var viewer = RenderViewer();

        Assert.True(Button(viewer, "Print")!.HasAttribute("disabled"));
        Assert.True(viewer.Tb().Hotkey("Mod+P").Element.HasAttribute("data-disabled"));
    }

    [Fact]
    public async Task PageField_ShouldGoToThePage_WhenOneIsTyped()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync(pageCount: 5);

        await viewer.Tb().NumberField("Page").EnterAsync("4");

        Assert.Equal(4, controller.CurrentPage);
        Assert.Equal(4, viewer.Tb().NumberField("Page").Value);
    }

    [Fact]
    public async Task ZoomMenu_ShouldShowTheFitMode_WhenADocumentOpens()
    {
        var viewer = RenderViewer();

        await Viewer.LoadDocumentAsync(pageCount: 1);

        Assert.Equal("Fit width", viewer.Tb().Select("Zoom").Text);
    }

    [Theory]
    [InlineData(PdfZoomMode.FitWidth, "Fit width")]
    [InlineData(PdfZoomMode.FitPage, "Fit page")]
    public void ZoomMenu_ShouldShowTheInitialZoom_WhenNoDocumentIsOpen(PdfZoomMode initial, string text)
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Options,
            new PdfViewerOptions { InitialZoom = initial }));

        Assert.Equal(text, viewer.Tb().Select("Zoom").Text);
    }

    [Theory]
    // The machine's culture decides whether a space comes before the percent sign.
    [InlineData(true, @"^200\s?%$")]
    [InlineData(false, "^Fit width$")]
    public async Task ZoomMenu_ShouldShowTheZoomTheNextDocumentOpensAt_WhenAZoomedDocumentCloses(bool keepZoom,
        string text)
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Options, new PdfViewerOptions { KeepZoom = keepZoom }));
        await Viewer.LoadDocumentAsync(pageCount: 1);
        await controller.SetZoomAsync(2);

        viewer.Render(parameters => parameters.Add(component => component.Source, (PdfSource?)null));

        Assert.Matches(text, viewer.Tb().Select("Zoom").Text);

        // A new initial zoom replaces a kept one while no document is open.
        viewer.Render(parameters => parameters.Add(component => component.Options,
            new PdfViewerOptions { KeepZoom = keepZoom, InitialZoom = PdfZoomMode.FitPage }));

        Assert.Equal("Fit page", viewer.Tb().Select("Zoom").Text);
    }

    [Theory]
    // The machine's culture decides whether a space comes before the percent sign.
    [InlineData(2, @"^200\s?%$")]
    // The viewer zooms to 1000% at most, and ignores a zoom that isn't a number.
    [InlineData(50, @"^1\D?000\s?%$")]
    [InlineData(double.NaN, "^Fit width$")]
    public async Task ZoomMenu_ShouldShowTheZoomTheNextDocumentOpensAt_WhenCodeSetsItWithNoDocumentOpen(double zoom,
        string text)
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Options, new PdfViewerOptions { KeepZoom = true }));

        await controller.SetZoomAsync(zoom);

        Assert.Matches(text, viewer.Tb().Select("Zoom").Text);
        Assert.Null(controller.Zoom);

        await Viewer.LoadDocumentAsync(pageCount: 1);

        Assert.Matches(text, viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task ZoomMenu_ShouldShowTheFitMode_WhenCodeSetsItWithNoDocumentOpen()
    {
        var controller = new PdfViewerController();
        // Set before the viewer renders, so the command waits for it.
        var zooming = controller.SetZoomAsync(PdfZoomMode.FitPage);

        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Options, new PdfViewerOptions { KeepZoom = true }));
        await zooming;

        Assert.Equal("Fit page", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task ZoomMenu_ShouldShowTheZoomCodeSet_WhenAClosedDocumentsReportComesLate()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Options, new PdfViewerOptions { KeepZoom = true }));
        await Viewer.LoadDocumentAsync(pageCount: 1);
        viewer.Render(parameters => parameters.Add(component => component.Source, (PdfSource?)null));

        await viewer.InvokeAsync(() => viewer.Instance.HandleZoomChangedAsync(new(3, null)));
        await controller.SetZoomAsync(2);

        Assert.Null(controller.Zoom);
        Assert.Matches(@"^200\s?%$", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task ZoomMenu_ShouldForgetTheZoomCodeSet_WhenADocumentOpensWithKeepZoomOff()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        viewer.Render(parameters => parameters.Add(component => component.Source, (PdfSource?)null));
        await controller.SetZoomAsync(2);

        viewer.Render(parameters => parameters.Add(component => component.Source, "/broken.pdf"));
        await Viewer.FailDocumentAsync(PdfErrorCode.InvalidPdf, "Broken");
        viewer.Render(parameters => parameters.Add(component => component.Options,
            new PdfViewerOptions { KeepZoom = true }));

        Assert.Equal("Fit width", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task ZoomMenu_ShouldZoomToTheChoice_WhenOneIsChosen()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await viewer.Tb().Select("Zoom").ChooseAsync("Fit page");

        Assert.Equal(PdfZoomMode.FitPage, controller.ZoomMode);
        Assert.Equal("Fit page", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task ZoomInButton_ShouldZoomFromTheShownZoom_WhenClicked()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        Viewer.FitZoom = 0.8;
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await Button(viewer, "Zoom in")!.ClickAsync(new MouseEventArgs());

        Assert.Equal((1.0, null), (controller.Zoom, controller.ZoomMode));
    }

    [Fact]
    public async Task OnZoomChanged_ShouldReportEachZoom_WhenTheToolbarIsHidden()
    {
        var controller = new PdfViewerController();
        var received = new List<ZoomChangedArgs>();
        RenderViewer(parameters => parameters.Add(component => component.ShowToolbar, false)
            .Add(component => component.Controller, controller)
            .Add(component => component.OnZoomChanged, (ZoomChangedArgs args) => received.Add(args)));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await controller.SetZoomAsync(20);

        Assert.Equal([new ZoomChangedArgs(1, PdfZoomMode.FitWidth), new ZoomChangedArgs(10, null)], received);
    }

    [Fact]
    public async Task Controller_ShouldForgetTheZoom_WhenTheDocumentCloses()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        viewer.Render(parameters => parameters.Add(component => component.Source, (PdfSource?)null));

        Assert.Equal((null, null), (controller.Zoom, controller.ZoomMode));
    }

    [Fact]
    public async Task Controller_ShouldTakeTheZoom_WhenItReplacesAnother()
    {
        var first = new PdfViewerController();
        var second = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, first));
        await Viewer.LoadDocumentAsync(pageCount: 1);
        await first.SetZoomAsync(2);

        viewer.Render(parameters => parameters.Add(component => component.Controller, second));

        Assert.Equal((2.0, null), (second.Zoom, second.ZoomMode));
        // The machine's culture decides whether a space comes before the percent sign.
        Assert.Matches(@"^200\s?%$", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public async Task Zoom_ShouldCarryOver_WhenKeepZoomIsOn()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Options, new PdfViewerOptions { KeepZoom = true }));
        await Viewer.LoadDocumentAsync(pageCount: 1);
        await controller.SetZoomAsync(2);

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        Assert.Equal((2.0, null), (controller.Zoom, controller.ZoomMode));
    }
}

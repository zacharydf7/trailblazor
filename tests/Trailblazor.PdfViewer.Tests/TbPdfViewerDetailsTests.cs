using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>The properties dialog and the side panel's attached files.</summary>
public sealed class TbPdfViewerDetailsTests : BunitContext
{
    private static readonly PdfAttachment[] Files =
        [new("a", "peaks.csv", "Heights of the peaks"), new("b", "route.gpx", null)];

    public TbPdfViewerDetailsTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/guide.pdf");
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount: 1200);
        return viewer;
    }

    private static IElement? Button(IRenderedComponent<TbPdfViewer> viewer, string name) =>
        viewer.FindAll("button").SingleOrDefault(button => button.GetAttribute("aria-label") == name);

    private static Task ShowPropertiesAsync(IRenderedComponent<TbPdfViewer> viewer) =>
        Button(viewer, "Document properties")!.ClickAsync(new MouseEventArgs());

    private static IEnumerable<(string, string)> Rows(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("[data-part=properties] [data-part=item]").Select(item =>
            (item.QuerySelector("dt")!.TextContent.Trim(), item.QuerySelector("dd")!.TextContent.Trim()));

    [Fact]
    public async Task Properties_ShouldShowEverythingTheDocumentSays_WhenTheButtonIsPressed()
    {
        var british = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        var created = new DateTimeOffset(2027, 1, 5, 9, 30, 0, TimeSpan.FromHours(2));
        Viewer.Properties = new()
        {
            Title = "Trail guide", Author = "Ranger Ana", Subject = "Day hikes", Keywords = "trails, maps",
            Creator = "Trail Writer 2", Producer = "Trail PDF 1.4", Created = created, Modified = created.AddDays(1),
            PdfVersion = "1.7", FileSize = 2_340_000,
        };
        var viewer = await OpenAsync();

        await ShowPropertiesAsync(viewer);

        Assert.Equal("Document properties", viewer.Tb().Dialog("Document properties").Element.QuerySelector("h2")!.TextContent);
        Assert.Equal([("Title", "Trail guide"), ("Author", "Ranger Ana"), ("Subject", "Day hikes"),
            // Versions of .NET differ in the comma after the weekday.
            ("Keywords", "trails, maps"), ("Created", created.ToString("f", british)),
            ("Modified", created.AddDays(1).ToString("f", british)), ("Application", "Trail Writer 2"),
            ("PDF producer", "Trail PDF 1.4"), ("PDF version", "1.7"),
            ("Number of pages", "1,200"), ("File size", "2.3 MB")], Rows(viewer));
    }

    [Fact]
    public async Task Properties_ShouldLeaveOutWhatTheDocumentDoesNotSay_WhenItSaysNothing()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Viewer.Properties = new() { Title = " ", FileSize = 0 };
        var viewer = await OpenAsync();

        await ShowPropertiesAsync(viewer);

        Assert.Equal([("Number of pages", "1,200"), ("File size", "0 B")], Rows(viewer));
    }

    [Fact]
    public async Task Properties_ShouldLeaveOutADate_WhenTheCulturesCalendarDoesNotReachIt()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
        Viewer.Properties = new()
        {
            Created = new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero),
            Modified = new DateTimeOffset(2027, 1, 5, 9, 30, 0, TimeSpan.Zero),
        };
        var viewer = await OpenAsync();

        await ShowPropertiesAsync(viewer);

        Assert.Equal(["Modified", "Number of pages"], Rows(viewer).Select(row => row.Item1));
    }

    [Fact]
    public async Task Properties_ShouldClose_WhenAnotherDocumentOpens()
    {
        var viewer = await OpenAsync();
        await ShowPropertiesAsync(viewer);
        var shown = viewer.FindAll("[data-part=properties]").Count;

        viewer.Render(parameters => parameters.Add(component => component.Source, "/map.pdf"));

        Assert.Equal((1, 0), (shown, viewer.FindAll("[data-part=properties]").Count));
    }

    [Fact]
    public async Task PropertiesButton_ShouldBeLeftOutButTheControllerStillGiveThem_WhenShowPropertiesIsOff()
    {
        var controller = new PdfViewerController();
        Viewer.Properties = new() { Title = "Trail guide" };
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowProperties, false)
            .Add(component => component.Controller, controller));

        var properties = await controller.GetPropertiesAsync(Xunit.TestContext.Current.CancellationToken);

        Assert.Null(Button(viewer, "Document properties"));
        Assert.Equal("Trail guide", properties.Title);
    }

    [Fact]
    public async Task AttachmentsTab_ShouldListTheFilesAndDownloadOne_WhenTheDocumentHasSome()
    {
        Viewer.Attachments = Files;
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SidePanelOpen, true));
        var tabs = viewer.Tb().Tabs("Pages and outline");

        await tabs.SelectAsync("Attachments");
        await Button(viewer, "Download route.gpx")!.ClickAsync(new MouseEventArgs());

        Assert.Equal(["Pages", "Outline", "Attachments"], tabs.Tabs);
        Assert.Equal(["peaks.csv", "route.gpx"],
            viewer.FindAll("[data-part=attachment-name]").Select(name => name.TextContent));
        Assert.Equal("Heights of the peaks", viewer.Find("[data-part=attachment-description]").TextContent);
        var command = Viewer.Commands.Single(each => each.Name == nameof(PdfViewerController.DownloadAttachmentAsync));
        Assert.Equal(["b"], command.Arguments);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AttachmentsTab_ShouldBeLeftOut_WhenTheDocumentHasNoneOrTheyAreOff(bool shown, bool some)
    {
        Viewer.Attachments = some ? Files : [];

        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SidePanelOpen, true)
            .Add(component => component.ShowAttachments, shown));

        Assert.Equal(["Pages", "Outline"], viewer.Tb().Tabs("Pages and outline").Tabs);
        Assert.Equal(shown ? 1 : 0, Viewer.Commands.Count(command =>
            command.Name == nameof(PdfViewerController.GetAttachmentsAsync)));
    }

    [Fact]
    public async Task AttachmentsTab_ShouldShowTheNextDocumentsFiles_WhenAnotherOneOpens()
    {
        Viewer.Attachments = Files;
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SidePanelOpen, true));
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Attachments");

        Viewer.Attachments = [new("a", "huts.txt", null)];
        viewer.Render(parameters => parameters.Add(component => component.Source, "/map.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 2);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Attachments");

        Assert.Equal("huts.txt", viewer.Find("[data-part=attachment-name]").TextContent);
    }

    [Fact]
    public async Task CopyAttachmentToAsync_ShouldCopyItsBytesOrFail_WhenGivenAnId()
    {
        var cancellation = Xunit.TestContext.Current.CancellationToken;
        var controller = new PdfViewerController();
        Viewer.Attachments = Files;
        Viewer.AttachmentBytes = new Dictionary<string, byte[]> { ["a"] = [1, 2, 3] };
        await OpenAsync(parameters => parameters.Add(component => component.Controller, controller));
        using var copied = new MemoryStream();
        using var empty = new MemoryStream();

        await controller.CopyAttachmentToAsync("a", copied, cancellationToken: cancellation);
        await controller.CopyAttachmentToAsync("b", empty, cancellationToken: cancellation);

        Assert.Equal([1, 2, 3], copied.ToArray());
        Assert.Empty(empty.ToArray());
        await Assert.ThrowsAsync<JSException>(() =>
            controller.CopyAttachmentToAsync("c", copied, cancellationToken: cancellation));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            controller.CopyAttachmentToAsync("a", copied, maximumSize: 2, cancellation));
    }
}

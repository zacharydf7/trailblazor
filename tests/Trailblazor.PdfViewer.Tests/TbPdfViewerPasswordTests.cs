using Bunit;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerPasswordTests : BunitContext
{
    private readonly FakePdfViewers _viewers;

    public TbPdfViewerPasswordTests()
    {
        this.AddTrailblazor();
        _viewers = Services.AddFakePdfViewers();
    }

    private FakePdfViewer Viewer => _viewers.Viewer;

    private IRenderedComponent<TbPdfViewer> RenderViewer(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null) =>
        Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Source, "/protected.pdf");
            more?.Invoke(parameters);
        });

    [Fact]
    public async Task Prompt_ShouldAskForThePassword_WhenTheDocumentNeedsOne()
    {
        var viewer = RenderViewer();

        await Viewer.SimulatePasswordRequiredAsync();

        var dialog = viewer.Tb().Dialog("Password needed");
        Assert.True(dialog.IsOpen);
        Assert.Contains("This document is protected.", dialog.Element.TextContent);
        Assert.Null(viewer.Tb().TextField("Password").Error);
    }

    [Fact]
    public async Task Prompt_ShouldSayThePasswordWasWrong_WhenItWasIncorrect()
    {
        var viewer = RenderViewer();

        await Viewer.SimulatePasswordRequiredAsync(incorrect: true);

        Assert.Equal("That password isn't right.", viewer.Tb().TextField("Password").Error);
    }

    [Fact]
    public async Task Prompt_ShouldTryThePasswordAndClose_WhenOpenIsChosen()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        await viewer.Tb().TextField("Password").EnterAsync("user");
        await viewer.Tb().Dialog("Password needed").ChooseAsync("Open");

        Assert.Equal(nameof(PdfViewerController.SubmitPasswordAsync), Viewer.Commands[^1].Name);
        Assert.Equal(["user"], Viewer.Commands[^1].Arguments);
        Assert.False(viewer.Tb().Dialog("Password needed").IsOpen);
    }

    [Fact]
    public async Task Prompt_ShouldTryThePassword_WhenTheFormIsSubmitted()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        await viewer.Tb().TextField("Password").EnterAsync("user");
        await viewer.Find("[data-part=password]").SubmitAsync();

        Assert.Equal(nameof(PdfViewerController.SubmitPasswordAsync), Viewer.Commands[^1].Name);
    }

    [Fact]
    public async Task Prompt_ShouldGiveUpTheDocument_WhenCanceled()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        await viewer.Tb().Dialog("Password needed").ChooseAsync("Cancel");

        Assert.Equal(nameof(PdfViewerController.CancelPasswordAsync), Viewer.Commands[^1].Name);
        Assert.False(viewer.Tb().Dialog("Password needed").IsOpen);
    }

    [Fact]
    public async Task Prompt_ShouldGiveUpTheDocument_WhenDismissed()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        await viewer.Tb().Dialog("Password needed").CancelAsync();

        Assert.Equal(nameof(PdfViewerController.CancelPasswordAsync), Viewer.Commands[^1].Name);
    }

    [Fact]
    public async Task Prompt_ShouldClose_WhenTheAppAnswersItself()
    {
        var controller = new PdfViewerController();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.OnPasswordRequired,
                (PasswordRequiredArgs _) => controller.SubmitPasswordAsync("user")));
        await Viewer.SimulatePasswordRequiredAsync();

        await Viewer.LoadDocumentAsync(pageCount: 1);

        Assert.False(viewer.Tb().Dialog().IsOpen);
    }

    [Fact]
    public async Task Prompt_ShouldClose_WhenTheDocumentFails()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        await Viewer.FailDocumentAsync(PdfErrorCode.PasswordRequired);

        Assert.False(viewer.Tb().Dialog().IsOpen);
    }

    [Fact]
    public async Task Prompt_ShouldUseTheLabels_WhenGivenSome()
    {
        var labels = new PdfViewerLabels
        {
            PasswordTitle = "Kennwort", PasswordDescription = "Geschützt.", Password = "Kennwort eingeben",
            PasswordIncorrect = "Falsch.", PasswordSubmit = "Weiter", PasswordCancel = "Abbrechen",
        };
        var viewer = RenderViewer(parameters => parameters.Add(component => component.Labels, labels));

        await Viewer.SimulatePasswordRequiredAsync(incorrect: true);

        var dialog = viewer.Tb().Dialog("Kennwort");
        Assert.Contains("Geschützt.", dialog.Element.TextContent);
        Assert.Equal("Falsch.", viewer.Tb().TextField("Kennwort eingeben").Error);
        Assert.Contains(dialog.Element.QuerySelectorAll("button"), button => button.TextContent.Trim() == "Weiter");
        Assert.Contains(dialog.Element.QuerySelectorAll("button"), button => button.TextContent.Trim() == "Abbrechen");
    }

    [Fact]
    public async Task OnPasswordRequired_ShouldLetTheAppAsk_WhenThePromptIsOff()
    {
        var received = new List<PasswordRequiredArgs>();
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowPasswordPrompt, false)
            .Add(component => component.OnPasswordRequired, (PasswordRequiredArgs args) => received.Add(args)));

        await Viewer.SimulatePasswordRequiredAsync(incorrect: true);

        Assert.Equal([new PasswordRequiredArgs(true)], received);
        Assert.False(viewer.Tb().Dialog().IsOpen);
    }

    [Fact]
    public async Task Viewer_ShouldNotAskForPasswords_WhenThePromptIsOffWithNoHandler()
    {
        RenderViewer(parameters => parameters.Add(component => component.ShowPasswordPrompt, false));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulatePasswordRequiredAsync());
    }

    [Fact]
    public async Task Prompt_ShouldClose_WhenAnotherDocumentOpens()
    {
        var viewer = RenderViewer();
        await Viewer.SimulatePasswordRequiredAsync();

        viewer.Render(parameters => parameters.Add(component => component.Source, "/other.pdf"));

        Assert.False(viewer.Tb().Dialog().IsOpen);
    }
}

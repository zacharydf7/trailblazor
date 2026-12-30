using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Trailblazor.Tests.Components;

public class DialogServiceTests : BunitContext
{
    public DialogServiceTests()
    {
        this.AddTrailblazor();
    }

    private IDialogService Dialogs => Services.GetRequiredService<IDialogService>();

    [Fact]
    public async Task ConfirmAsync_ShouldKeepEveryDialog_WhenDialogsAreOpenedFromManyThreadsAtOnce()
    {
        // Resolved before the threads start, since the first resolution builds the test's service provider.
        var dialogs = Dialogs;
        await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                _ = dialogs.ConfirmAsync("Delete trail", "Delete it?");
            }
        })));

        Assert.Equal(4000, dialogs.OpenDialogs.Distinct().Count());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task TbDialogTitle_ShouldWarnOnlyOnceAndOnlyWithoutAHeader_WhenTheHeaderIsHiddenOrShown(
        bool showHeader, int warnings)
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbDialogTitle>>(new FakeLogger<TbDialogTitle>(logs));
        var host = Render<DialogHost>();

        _ = Dialogs.Show<TitledDialog, bool>("Delete Pine Hollow", options: new() { ShowHeader = showHeader });
        var title = host.WaitForComponent<TitledDialog>();
        await title.InvokeAsync(() => title.Instance.Trips = 4);

        Assert.Equal(warnings, logs.GetSnapshot().Count(log => log.Level == LogLevel.Warning));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dialog_ShouldBeCanceled_WhenTheAppGoesToAnotherPage(bool modal)
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting", options: new() { Modal = modal });
        host.WaitForElement("dialog");

        Services.GetRequiredService<NavigationManager>().NavigateTo("/elsewhere");

        var result = await dialog.Result.WaitAsync(TimeSpan.FromSeconds(5),
            Xunit.TestContext.Current.CancellationToken);
        Assert.False(result.Confirmed);
        host.WaitForAssertion(() => Assert.Empty(host.FindAll("dialog")));
    }

    [Fact]
    public void Dialog_ShouldStayOpen_WhenOnlyTheQueryStringOrTheFragmentChanges()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var host = Render<DialogHost>();
        // The page the query string is compared with is the one the app is at now, not the one the host started on.
        navigation.NavigateTo("/trails");
        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting");
        host.WaitForElement("dialog");

        // Nor do a trailing slash or other capitals make another page, as for a nav link.
        navigation.NavigateTo("/trails?tab=maps");
        navigation.NavigateTo("/trails?tab=maps#north");
        navigation.NavigateTo("/Trails/");

        Assert.False(dialog.Result.IsCompleted);
        Assert.Single(Dialogs.OpenDialogs);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, false)]
    public void Dialog_ShouldStayOpen_WhenTheAppOrItsOptionsKeepItAcrossPages(bool appWide, bool? own)
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.CloseOnNavigation = appWide);
        var host = Render<DialogHost>();
        var kept = Dialogs.Show<GreetingDialog, string>("Greeting", options: new() { CloseOnNavigation = own });
        // The other way round, a dialog's own option closes it where the app keeps its dialogs.
        var closed = Dialogs.Show<GreetingDialog, string>("Other", options: new() { CloseOnNavigation = true });
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll("dialog").Count));

        Services.GetRequiredService<NavigationManager>().NavigateTo("/elsewhere");

        host.WaitForAssertion(() => Assert.True(closed.Result.IsCompleted));
        Assert.False(kept.Result.IsCompleted);
        Assert.Equal([kept], Dialogs.OpenDialogs);
    }

    [Fact]
    public void Dialog_ShouldStayOpen_WhenThePageTheAppGoesToOpensItAsItRenders()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        DialogReference<string>? opened = null;
        // As the router does: it hears of the navigation before the host, and renders the new page at once.
        navigation.LocationChanged += (_, _) => opened = Dialogs.Show<GreetingDialog, string>("Welcome");
        var host = Render<DialogHost>();
        var old = Dialogs.Show<GreetingDialog, string>("Greeting");
        host.WaitForElement("dialog");

        navigation.NavigateTo("/elsewhere");

        host.WaitForAssertion(() => Assert.True(old.Result.IsCompleted));
        Assert.False(opened!.Result.IsCompleted);
        Assert.Equal([opened], Dialogs.OpenDialogs);
    }

    [Fact]
    public void Dialog_ShouldStayOpen_WhenANavigationLockInItsContentStopsTheNavigation()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<UnsavedDialog, string>("Edit trail");
        host.WaitForElement("dialog");

        Services.GetRequiredService<NavigationManager>().NavigateTo("/elsewhere");

        Assert.False(dialog.Result.IsCompleted);
        Assert.Single(host.FindAll("dialog"));
    }

    [Fact]
    public void TbDialog_ShouldStayOpen_WhenTheAppGoesToAnotherPageUnderIt()
    {
        Render<DialogHost>();
        var cut = Render<TbDialog>(parameters => parameters.Add(dialog => dialog.Open, true)
            .Add(dialog => dialog.Title, "Notes").AddChildContent("Notes"));

        Services.GetRequiredService<NavigationManager>().NavigateTo("/elsewhere");

        Assert.Single(Dialogs.OpenDialogs);
        Assert.NotNull(cut.Find("dialog"));
    }

    [Fact]
    public void ShowAsync_ShouldRenderATitledDialogWithItsParameters_WhenCalled()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));

        var dialog = host.WaitForElement("dialog");
        Assert.Equal(host.Find("h2").Id, dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("Greeting", host.Find("h2").TextContent);
        Assert.Contains("Hello Ada", host.Find("[data-part=body]").TextContent);
        Assert.Contains("tb-dialog--medium", dialog.ClassList);
        Assert.Null(dialog.GetAttribute("popover"));
    }

    [Fact]
    public void ShowAsync_ShouldMarkTheDialogWithItsPosition_WhenGivenOne()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting",
            options: new() { Position = DialogPosition.BottomEnd });

        Assert.Contains("tb-dialog--position-bottomend", host.WaitForElement("dialog").ClassList);
    }

    [Fact]
    public void ShowAsync_ShouldTakeTheAppWideDismissalSettings_WhenItsOptionsLeaveThemUnset()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.DismissOnBackdrop = false);

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", options: new() { Size = DialogSize.Large });

        var dialog = Assert.Single(Dialogs.OpenDialogs);
        Assert.Equal((false, true), (dialog.Options.DismissOnBackdrop, dialog.Options.DismissOnEscape));
    }

    [Fact]
    public void Show_ShouldTakeTheAppWideSizeWidthAndCloseButton_WhenItsOptionsLeaveThemUnset()
    {
        Services.Configure<TrailblazorOptions>(options => (options.Dialogs.Size, options.Dialogs.Width,
            options.Dialogs.CloseButton) = (DialogSize.Fit, "40rem", false));

        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting");

        Assert.Equal((DialogSize.Fit, "40rem", false), (dialog.Options.Size, dialog.Options.Width, dialog.CloseButton));
    }

    [Theory]
    [InlineData(DialogSize.Small, null)]
    [InlineData(null, "30rem")]
    public void Show_ShouldLeaveOutTheAppWideWidth_WhenItsOptionsSetASizeOrAWidth(DialogSize? size, string? width)
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.Width = "40rem");

        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting", options: new() { Size = size, Width = width });

        Assert.Equal(width, dialog.Options.Width);
        Assert.Equal(size ?? DialogSize.Medium, dialog.Size);
    }

    [Theory]
    [InlineData("ConfirmAsync", true)]
    [InlineData("CloseAsync(true)", true)]
    [InlineData("CloseAsync(false)", false)]
    [InlineData("CancelAsync", false)]
    public async Task ConfirmAsync_ShouldSayYesOnlyToAConfirmedTrue_WhenItsDialogIsClosedFromCode(string close,
        bool expected)
    {
        // The service an app gets, not the fake that bUnit's AddTrailblazor puts in its place.
        var dialogs = Services.GetRequiredService<DialogService>();
        var asking = dialogs.ConfirmAsync("Delete?", "This can't be undone.");
        var confirm = (DialogReference<bool>)Assert.Single(dialogs.OpenDialogs);

        await (close switch
        {
            "ConfirmAsync" => confirm.ConfirmAsync(),
            "CloseAsync(true)" => confirm.CloseAsync(true),
            "CloseAsync(false)" => confirm.CloseAsync(false),
            _ => confirm.CancelAsync(),
        });

        Assert.Equal(expected, await asking);
    }

    [Theory]
    [InlineData("ConfirmAsync", true)]
    [InlineData("CloseAsync(true)", true)]
    [InlineData("CloseAsync(false)", false)]
    [InlineData("CancelAsync", false)]
    public async Task ShowAsync_ShouldSayYesOnlyToAConfirmedTrue_WhenADialogWithNoResultIsClosedFromCode(string close,
        bool expected)
    {
        // The service an app gets, not the fake that bUnit's AddTrailblazor puts in its place.
        var dialogs = Services.GetRequiredService<DialogService>();
        var showing = dialogs.ShowAsync<NoticeDialog>("Trail notice");
        var notice = (DialogReference<bool>)Assert.Single(dialogs.OpenDialogs);

        await (close switch
        {
            "ConfirmAsync" => notice.ConfirmAsync(),
            "CloseAsync(true)" => notice.CloseAsync(true),
            "CloseAsync(false)" => notice.CloseAsync(false),
            _ => notice.CancelAsync(),
        });

        Assert.Equal(expected, await showing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShowAsync_ShouldReturnTheBool_WhenGivenOnlyADialogThatClosesWithOne(bool answer)
    {
        var dialogs = Services.GetRequiredService<DialogService>();
        var showing = dialogs.ShowAsync<TitledDialog>("Trail");

        await ((DialogReference<bool>)Assert.Single(dialogs.OpenDialogs)).CloseAsync(answer);

        Assert.Equal(answer, await showing);
        var faked = Dialogs.ShowAsync<TitledDialog>("Trail");
        await Dialogs.OpenDialogs.OfType<DialogReference<bool>>().Last().CloseAsync(answer);
        Assert.Equal(answer, await faked);
    }

    [Fact]
    public void ConfirmAndAlert_ShouldStayOpenOnABackdropClickButTakeEscape_WhenTheAppKeepsTheDefaults()
    {
        _ = Dialogs.ConfirmAsync("Delete?", "This can't be undone.");
        _ = Dialogs.AlertAsync("Saved", "Your report was saved.");

        Assert.Equal(2, Dialogs.OpenDialogs.Count);
        Assert.All(Dialogs.OpenDialogs, dialog => Assert.Equal((false, true),
            (dialog.Options.DismissOnBackdrop, dialog.Options.DismissOnEscape)));
    }

    [Fact]
    public void ConfirmAndAlert_ShouldTakeTheOptionsAndKeepTheDefaultsTheyLeaveOut_WhenGivenOptions()
    {
        _ = Dialogs.ConfirmAsync("Delete?", "This can't be undone.", telemetryName: "delete",
            options: new() { Size = DialogSize.Large, Position = DialogPosition.Top, DismissOnEscape = false });
        _ = Dialogs.AlertAsync("Saved", "Your report was saved.", telemetryName: "report-saved",
            options: new() { DismissOnBackdrop = true, TelemetryName = "saved" });
        _ = Dialogs.AlertAsync("Moved", "Your report was moved.", options: new() { TelemetryName = "moved" });

        var (confirm, alert) = (Dialogs.OpenDialogs[0], Dialogs.OpenDialogs[1]);
        Assert.Equal((DialogSize.Large, DialogPosition.Top, false, false, "delete"), (confirm.Options.Size,
            confirm.Options.Position, confirm.Options.DismissOnEscape, confirm.Options.DismissOnBackdrop,
            confirm.Options.TelemetryName));
        Assert.Equal((DialogSize.Small, true, "report-saved"),
            (alert.Options.Size, alert.Options.DismissOnBackdrop, alert.Options.TelemetryName));
        Assert.Equal("moved", Dialogs.OpenDialogs[2].Options.TelemetryName);
    }

    [Fact]
    public void ShowAsync_ShouldKeepItsOwnDismissalOptions_WhenTheyDifferFromTheAppWideSettings()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.DismissOnEscape = false);

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting",
            options: new() { DismissOnEscape = true, DismissOnBackdrop = false });

        var options = Dialogs.OpenDialogs.Single().Options;
        Assert.Equal((false, true), (options.DismissOnBackdrop, options.DismissOnEscape));
    }

    [Fact]
    public void ShowAsync_ShouldTakeTheAppWideLayerUnlessItsOptionsSetOne_WhenTheAppKeepsDialogsOnThePage()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.TopLayer = false);

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting");
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", options: new() { TopLayer = true });

        Assert.Equal([false, true], Dialogs.OpenDialogs.Select(dialog => dialog.Options.TopLayer));
    }

    [Fact]
    public async Task CloseAsync_ShouldCompleteWithTheValueAndRemoveTheDialog_WhenTheDialogConfirms()
    {
        var host = Render<DialogHost>();
        var showing = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));

        await host.WaitForElement("[data-testid=accept]").ClickAsync(new());

        var result = await showing;
        Assert.True(result.Confirmed);
        Assert.Equal("Ada", result.Value);
        Assert.Empty(host.FindAll("dialog"));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Theory]
    [InlineData("accept", true)]
    [InlineData("cancel", false)]
    public async Task ShowAsync_ShouldReturnWhetherItWasConfirmed_WhenTheDialogHasNoResult(string button,
        bool confirmed)
    {
        var host = Render<DialogHost>();
        var showing = Dialogs.ShowAsync<NoticeDialog>("Notice");

        await host.WaitForElement($"[data-testid={button}]").ClickAsync(new());

        Assert.Equal(confirmed, await showing);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task Show_ShouldResolveAsConfirmed_WhenANoResultDialogIsConfirmed()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<NoticeDialog>("Notice");

        await host.WaitForElement("[data-testid=accept]").ClickAsync(new());

        Assert.Equal(DialogResult<bool>.Ok(true), await dialog.Result);
    }

    [Fact]
    public async Task ConfirmAsync_ShouldThrow_WhenTheDialogHasAResult()
    {
        Render<DialogHost>();
        var dialog = Dialogs.Show<SmallDialog, string>("Small");

        await Assert.ThrowsAsync<InvalidOperationException>(() => ((DialogReference)dialog).ConfirmAsync());
    }

    [Fact]
    public void Show_ShouldTakeTheContentsDefaultTitle_WhenOpenedWithoutOne()
    {
        var host = Render<DialogHost>();

        var dialog = Dialogs.Show<TrailNotesDialog, string>();

        host.WaitForAssertion(() => Assert.Equal("Trail notes", host.Find("dialog h2").TextContent));
        Assert.Equal("Trail notes", dialog.Title);
    }

    [Fact]
    public void Show_ShouldKeepTheCallersTitle_WhenTheContentHasADefault()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.Show<TrailNotesDialog, string>("Pine Hollow notes");

        host.WaitForAssertion(() => Assert.Equal("Pine Hollow notes", host.Find("dialog h2").TextContent));
    }

    [Fact]
    public void Show_ShouldThrow_WhenNeitherTheCallerNorTheContentGivesATitle()
    {
        var typed = Assert.Throws<ArgumentException>(() => Dialogs.Show<SmallDialog, string>());
        var dynamic = Assert.Throws<ArgumentException>(() => Dialogs.ShowDynamic<string>(typeof(SmallDialog)));

        Assert.StartsWith("Give SmallDialog a title, or override its DefaultTitle.", typed.Message);
        Assert.Equal("title", dynamic.ParamName);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task Show_ShouldReportTheMissingTitleToTheRenderer_WhenTheContentsDefaultTitleIsBlank()
    {
        _ = Render<DialogHost>();

        _ = Dialogs.Show<BlankTitleDialog, string>();

        var exception = await Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5),
            Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("BlankTitleDialog has no title. Pass one, or have its DefaultTitle return one.",
            exception.Message);
    }

    [Fact]
    public void Show_ShouldTakeTheContentsDefaultTitle_WhenTheCallersTitleIsBlank()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowDynamic<string>(typeof(TrailNotesDialog), " ");

        host.WaitForAssertion(() => Assert.Equal("Trail notes", host.Find("dialog h2").TextContent));
    }

    [Fact]
    public async Task ConfirmAsync_ShouldThrow_WhenTheTitleIsBlank()
    {
        var confirm = await Assert.ThrowsAsync<ArgumentException>(() => Dialogs.ConfirmAsync(" ", "Delete the trail?"));
        var alert = await Assert.ThrowsAsync<ArgumentException>(() => Dialogs.AlertAsync("", "Trail closed."));

        Assert.Equal(("title", "title"), (confirm.ParamName, alert.ParamName));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task CloseButton_ShouldCancelTheDialog_WhenClicked()
    {
        var host = Render<DialogHost>();
        var showing = Dialogs.ShowAsync<GreetingDialog, string>("Greeting");

        await host.WaitForElement("[data-part=close]").ClickAsync(new());

        var result = await showing;
        Assert.False(result.Confirmed);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ConfirmAsync_ShouldReturnTrue_WhenTheConfirmButtonIsClicked()
    {
        var host = Render<DialogHost>();
        var confirming = Dialogs.ConfirmAsync("Delete?", "This can't be undone.", "Delete", tone: Tone.Danger);

        var buttons = host.WaitForElements("[data-part=actions] button", 2);
        Assert.Contains("This can't be undone.", host.Find("[data-part=body]").TextContent);
        Assert.Contains("tb-button--danger", buttons[1].ClassList);
        await buttons[1].ClickAsync(new());

        Assert.True(await confirming);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task AskAsync_ShouldAnswerByTheButtonClicked_WhenSaveOrDontSaveIsClicked(int button, bool expected)
    {
        var host = Render<DialogHost>();
        var asking = Dialogs.AskAsync("Close the plan?", "It has changes you haven't saved.", "Save", "Don't save");

        var buttons = host.WaitForElements("[data-part=actions] button", 3);
        Assert.Equal(["Cancel", "Don't save", "Save"], buttons.Select(each => each.TextContent.Trim()));
        await buttons[button == 1 ? 2 : 1].ClickAsync(new());

        Assert.Equal(expected, await asking);
    }

    [Fact]
    public async Task AskAsync_ShouldAnswerNull_WhenCanceled()
    {
        var host = Render<DialogHost>();
        var asking = Dialogs.AskAsync("Close the plan?", "It has changes you haven't saved.", "Save", "Don't save");

        await host.WaitForElements("[data-part=actions] button", 3)[0].ClickAsync(new());

        Assert.Null(await asking);
    }

    [Fact]
    public async Task AskAsync_ShouldShowRichContentThatDescribesTheDialog_WhenGivenContent()
    {
        var host = Render<DialogHost>();
        RenderFragment message = builder => builder.AddMarkupContent(0, "<b>Pine Hollow</b> has changes.");
        var asking = Dialogs.AskAsync("Close the plan?", message, "Save", "Don't save");

        var shown = host.WaitForElement("[data-part=message]");
        Assert.Equal("Pine Hollow", shown.QuerySelector("b")!.TextContent);
        Assert.Equal(shown.Id, host.Find("dialog").GetAttribute("aria-describedby"));
        await host.FindAll("[data-part=actions] button")[1].ClickAsync(new());

        Assert.False(await asking);
    }

    [Theory]
    [InlineData("", "Don't save")]
    [InlineData("Save", " ")]
    public async Task AskAsync_ShouldThrow_WhenGivenABlankAnswer(string confirmText, string denyText) =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Dialogs.AskAsync("Close?", "Unsaved.", confirmText, denyText));

    [Fact]
    public async Task ConfirmAsync_ShouldShowRichContentThatDescribesTheDialog_WhenGivenContent()
    {
        var host = Render<DialogHost>();
        RenderFragment message = builder =>
        {
            builder.AddContent(0, "Delete ");
            builder.OpenElement(1, "strong");
            builder.AddContent(2, "Pine Hollow loop");
            builder.CloseElement();
            builder.AddContent(3, "?");
        };
        var confirming = Dialogs.ConfirmAsync("Delete trail?", message, "Delete", tone: Tone.Danger);

        var dialog = host.WaitForElement("dialog");
        var description = host.Find($"#{dialog.GetAttribute("aria-describedby")}");
        Assert.Equal("Pine Hollow loop", description.QuerySelector("strong")!.TextContent);
        await host.FindAll("[data-part=actions] button")[1].ClickAsync(new());

        Assert.True(await confirming);
    }

    [Fact]
    public async Task AlertAsync_ShouldShowRichContent_WhenGivenContent()
    {
        var host = Render<DialogHost>();
        var alerting = Dialogs.AlertAsync("Deleted", builder =>
        {
            builder.OpenElement(0, "ul");
            builder.OpenElement(1, "li");
            builder.AddContent(2, "Pine Hollow loop");
            builder.CloseElement();
            builder.CloseElement();
        });

        Assert.Equal("Pine Hollow loop", host.WaitForElement("[data-part=message] li").TextContent);
        await host.Find("[data-part=actions] button").ClickAsync(new());

        await alerting;
    }

    [Fact]
    public void ShowAsync_ShouldListDialogsNewestLast_WhenTwoAreOpen()
    {
        Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("First");
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Second");

        Assert.Equal(["First", "Second"], Dialogs.OpenDialogs.Select(dialog => dialog.Title));
    }

    [Fact]
    public void ShowAsync_ShouldNameTheDialogWithoutAHeader_WhenShowHeaderIsOff()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", options: new() { ShowHeader = false, Modal = false });

        var dialog = host.WaitForElement("dialog");
        var title = host.Find($"#{dialog.GetAttribute("aria-labelledby")}");
        Assert.Equal("Greeting", title.TextContent);
        Assert.Contains("tb-visually-hidden", title.ClassList);
        Assert.Empty(host.FindAll("header"));
    }

    [Fact]
    public async Task ShowHeader_ShouldHideAndRestoreTheHeader_WhenTheDialogChangesItWhileOpen()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<HeaderDialog, string>("Settings");

        await host.WaitForElement("[data-testid=toggle-header]").ClickAsync(new());
        host.WaitForAssertion(() => Assert.Empty(host.FindAll("header")));
        Assert.Equal("Settings", host.Find($"#{host.Find("dialog").GetAttribute("aria-labelledby")}").TextContent);
        await host.Find("[data-testid=toggle-header]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal("Settings", host.Find("header h2").TextContent));
    }

    [Fact]
    public async Task CloseButton_ShouldGoAway_WhenTheDialogTurnsItOffWhileOpen()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<HeaderDialog, string>("Settings");

        await host.WaitForElement("[data-testid=toggle-close]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Empty(host.FindAll("[data-part=close]")));
        Assert.Single(host.FindAll("header"));
    }

    [Fact]
    public async Task WindowButtons_ShouldTurnIntoRestore_WhenTheDialogIsMinimizedOrMaximized()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Minimizable = true, Maximizable = true });
        var minimize = host.WaitForElement("[data-part=minimize]");
        Assert.Equal(("Minimize", "Maximize"), Labels(host));

        await minimize.ClickAsync(new());
        host.WaitForAssertion(() => Assert.Equal(("Restore", "Maximize"), Labels(host)));
        await host.Find("[data-part=maximize]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal(("Minimize", "Restore"), Labels(host)));
    }

    [Fact]
    public async Task ShowHeader_ShouldRestoreAMinimizedDialog_WhenTheDialogHidesItsHeader()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<HeaderDialog, string>("Settings", options: new() { Modal = false, Minimizable = true });
        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());

        await host.Find("[data-testid=toggle-header]").ClickAsync(new());

        Assert.Equal(DialogWindowState.Normal, Dialogs.OpenDialogs.Single().WindowState);
    }

    [Fact]
    public void ShowAsync_ShouldWordTheHeaderAndMenusFromTheLabels_WhenTheOptionsGiveThem()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new()
        {
            Modal = false, Draggable = true, Resizable = true, Minimizable = true, Maximizable = true,
            Labels = new()
            {
                Close = "Shut", Minimize = "Tuck", Maximize = "Grow", Move = "Shift", MoveHint = "Arrows shift it.",
                Resize = "Sizes", ResizeHint = "Arrows size it.", PositionCenter = "Middle", PositionTop = "Up",
                PositionBottom = "Down", PositionStart = "Lead", PositionEnd = "Trail", PositionTopStart = "Up lead",
                PositionTopEnd = "Up trail", PositionBottomStart = "Down lead", PositionBottomEnd = "Down trail",
                SizeSmall = "Narrow", SizeMedium = "Usual", SizeLarge = "Wide", SizeExtraLarge = "Widest",
            },
        });

        var move = host.WaitForElement("[data-part=move] [data-part=trigger]");
        var grip = host.Find("[data-part=resize] [data-part=trigger]");
        Assert.Equal(("Shut", "Tuck", "Grow"), (host.Find("[data-part=close]").GetAttribute("aria-label"),
            host.Find("[data-part=minimize]").GetAttribute("aria-label"),
            host.Find("[data-part=maximize]").GetAttribute("aria-label")));
        Assert.Equal(("Shift", "Arrows shift it.", "Sizes", "Arrows size it."), (move.GetAttribute("aria-label"),
            host.Find($"#{move.GetAttribute("aria-describedby")}").TextContent, grip.GetAttribute("aria-label"),
            host.Find($"#{grip.GetAttribute("aria-describedby")}").TextContent));
        Assert.Equal(["Middle", "Up", "Down", "Lead", "Trail", "Up lead", "Up trail", "Down lead", "Down trail"],
            host.FindAll("[data-part=move] [role=menuitem]").Select(item => item.TextContent.Trim()));
        Assert.Equal(["Narrow", "Usual", "Wide", "Widest"],
            host.FindAll("[data-part=resize] [role=menuitem]").Select(item => item.TextContent.Trim()));
    }

    [Theory]
    [InlineData(DialogWindowState.Minimized, "minimize")]
    [InlineData(DialogWindowState.Maximized, "maximize")]
    public void ShowAsync_ShouldNameTheRestoreButtonFromTheLabels_WhenTheDialogOpensMinimizedOrMaximized(
        DialogWindowState state, string part)
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new()
        {
            Modal = false, Minimizable = true, Maximizable = true, WindowState = state,
            Labels = new() { Restore = "Bring back" },
        });

        Assert.Equal("Bring back", host.WaitForElement($"[data-part={part}]").GetAttribute("aria-label"));
    }

    [Fact]
    public void ShowAsync_ShouldOfferAMoveButtonAndAResizeGripWithHints_WhenANonModalDialogIsDraggableAndResizable()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Draggable = true, Resizable = true });

        var move = host.WaitForElement("[data-part=move] [data-part=trigger]");
        var grip = host.Find("[data-part=resize] [data-part=trigger]");
        Assert.Equal(("Move", "Resize"), (move.GetAttribute("aria-label"), grip.GetAttribute("aria-label")));
        Assert.Equal(("menu", "menu"), (move.GetAttribute("aria-haspopup"), grip.GetAttribute("aria-haspopup")));
        Assert.Equal("Arrow keys move the dialog.", host.Find($"#{move.GetAttribute("aria-describedby")}").TextContent);
        Assert.Equal("Arrow keys resize the dialog.",
            host.Find($"#{grip.GetAttribute("aria-describedby")}").TextContent);
        Assert.Contains("tb-dialog--draggable", host.Find("dialog").ClassList);
        Assert.Contains("tb-dialog--resizable", host.Find("dialog").ClassList);
    }

    [Fact]
    public void Menus_ShouldOfferEveryPlaceAndEverySizeButFull_WhenTheDialogIsDraggableAndResizable()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Draggable = true, Resizable = true });

        host.WaitForElement("[data-part=move]");
        Assert.Equal(["Center", "Top", "Bottom", "Start", "End", "Top start", "Top end", "Bottom start", "Bottom end"],
            host.FindAll("[data-part=move] [role=menuitem]").Select(item => item.TextContent.Trim()));
        Assert.Equal(["Small", "Medium", "Large", "Extra large"],
            host.FindAll("[data-part=resize] [role=menuitem]").Select(item => item.TextContent.Trim()));
    }

    [Fact]
    public async Task MenuItems_ShouldTellTheBrowserDialogItsNewPlaceAndSize_WhenChosen()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("moveTo", _ => true).SetVoidResult();
        handle.SetupVoid("resizeTo", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Draggable = true, Resizable = true, Size = DialogSize.Small });
        host.WaitForElement("[data-part=move]");

        await MenuItem(host, "move", "Top end").ClickAsync(new());
        await MenuItem(host, "resize", "Large").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal(["tb-dialog--position-center", "tb-dialog--position-topend"],
            handle.VerifyInvoke("moveTo").Arguments));
        host.WaitForAssertion(() => Assert.Equal(["tb-dialog--small", "tb-dialog--large"],
            handle.VerifyInvoke("resizeTo").Arguments));
    }

    [Fact]
    public async Task MoveMenu_ShouldStillTellTheBrowserDialog_WhenTheCurrentPlaceIsChosen()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("moveTo", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false, Draggable = true });
        host.WaitForElement("[data-part=move]");

        await MenuItem(host, "move", "Center").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal(["tb-dialog--position-center", "tb-dialog--position-center"],
            handle.VerifyInvoke("moveTo").Arguments));
    }

    [Fact]
    public void ShowAsync_ShouldOfferNeitherMoveNorResize_WhenTheDialogIsModal()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Draggable = true, Resizable = true });

        var dialog = host.WaitForElement("dialog");
        Assert.Empty(host.FindAll("[data-part=move], [data-part=resize]"));
        Assert.DoesNotContain("tb-dialog--draggable", dialog.ClassList);
        Assert.DoesNotContain("tb-dialog--resizable", dialog.ClassList);
    }

    [Fact]
    public async Task DraggableAndResizable_ShouldAddAndRemoveTheMoveButtonAndTheGrip_WhenSetOnTheOpenDialog()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false });
        var dialog = Dialogs.OpenDialogs.Single();
        host.WaitForElement("dialog");

        await host.InvokeAsync(() => (dialog.Draggable, dialog.Resizable) = (true, true));
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll("[data-part=move], [data-part=resize]").Count));
        Assert.Contains("tb-dialog--draggable", host.Find("dialog").ClassList);
        Assert.Contains("tb-dialog--resizable", host.Find("dialog").ClassList);
        await host.InvokeAsync(() => (dialog.Draggable, dialog.Resizable) = (false, false));

        host.WaitForAssertion(() => Assert.Empty(host.FindAll("[data-part=move], [data-part=resize]")));
        Assert.DoesNotContain("tb-dialog--draggable", host.Find("dialog").ClassList);
        Assert.DoesNotContain("tb-dialog--resizable", host.Find("dialog").ClassList);
    }

    [Fact]
    public async Task Minimizable_ShouldAddTheButtonAndRestoreTheDialogAsItGoes_WhenSetOnAndOff()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false });
        var dialog = Dialogs.OpenDialogs.Single();
        host.WaitForElement("dialog");
        Assert.Empty(host.FindAll("[data-part=minimize]"));

        await host.InvokeAsync(() => dialog.Minimizable = true);
        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());
        Assert.Equal(DialogWindowState.Minimized, dialog.WindowState);
        await host.InvokeAsync(() => dialog.Minimizable = false);

        Assert.Equal(DialogWindowState.Normal, dialog.WindowState);
        host.WaitForAssertion(() => Assert.Empty(host.FindAll("[data-part=minimize]")));
    }

    [Fact]
    public async Task Minimizable_ShouldBlockThePageAgain_WhenTurnedOffWhileAModalIsMinimized()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setState", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Minimizable = true });
        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());
        var dialog = Dialogs.OpenDialogs.Single();

        await host.InvokeAsync(() => dialog.Minimizable = false);

        host.WaitForAssertion(() => Assert.Equal(["normal", true], handle.Invocations["setState"][^1].Arguments));
    }

    [Fact]
    public async Task Maximizable_ShouldAddAndRemoveTheButton_WhenSetOnTheOpenDialog()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes");
        var dialog = Dialogs.OpenDialogs.Single();
        host.WaitForElement("dialog");

        await host.InvokeAsync(() => dialog.Maximizable = true);
        host.WaitForElement("[data-part=maximize]");
        await host.InvokeAsync(() => dialog.Maximizable = false);

        host.WaitForAssertion(() => Assert.Empty(host.FindAll("[data-part=maximize]")));
    }

    [Fact]
    public void ShowAsync_ShouldGiveEachHeaderButtonItsAttributes_WhenTheOptionsSetThem()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new()
        {
            Modal = false, Minimizable = true, Maximizable = true,
            WindowButtonAttributes = new()
            {
                Minimize = new Dictionary<string, object> { ["id"] = "notes-minimize" },
                Maximize = new Dictionary<string, object> { ["id"] = "notes-maximize" },
                Close = new Dictionary<string, object> { ["id"] = "notes-close", ["data-testid"] = "close-notes" },
            },
        });

        Assert.Equal("minimize", host.WaitForElement("#notes-minimize").GetAttribute("data-part"));
        Assert.Equal("maximize", host.Find("#notes-maximize").GetAttribute("data-part"));
        var close = host.Find("#notes-close");
        Assert.Equal(("close", "close-notes"), (close.GetAttribute("data-part"), close.GetAttribute("data-testid")));
    }

    [Fact]
    public void ConfirmAlertAndPrompt_ShouldGiveEachAnswerButtonItsAttributes_WhenTheOptionsSetThem()
    {
        var host = Render<DialogHost>();
        var options = new DialogOptions
        {
            AnswerButtonAttributes = new()
            {
                Confirm = new Dictionary<string, object> { ["data-testid"] = "yes" },
                Deny = new Dictionary<string, object> { ["data-testid"] = "no" },
                Cancel = new Dictionary<string, object> { ["data-testid"] = "cancel" },
            },
        };

        _ = Dialogs.AskAsync("Close the trip?", "It has changes.", "Save", "Don't save", options: options);
        host.WaitForElement("[data-testid=yes]");
        Assert.Equal(["cancel Cancel", "no Don't save", "yes Save"], Answers(host));
        _ = Dialogs.CloseAllAsync();
        host.WaitForAssertion(() => Assert.Empty(Answers(host)));

        _ = Dialogs.AlertAsync("Saved", "The trip is saved.", options: options);
        host.WaitForAssertion(() => Assert.Equal(["yes OK"], Answers(host)));
        _ = Dialogs.CloseAllAsync();
        host.WaitForAssertion(() => Assert.Empty(Answers(host)));

        _ = Dialogs.PromptAsync("Rename", "Name", options: options);
        host.WaitForAssertion(() => Assert.Equal(["cancel Cancel", "yes OK"], Answers(host)));
    }

    private static IEnumerable<string> Answers(IRenderedComponent<DialogHost> host) =>
        host.FindAll("[data-part=actions] button").Select(button =>
            $"{button.GetAttribute("data-testid")} {button.TextContent.Trim()}");

    [Fact]
    public void CustomHeader_ShouldShowInPlaceOfTheTitleAndButtonsAndKeepMove_WhenTheContentHasATbDialogHeader()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<BarDialog, string>("Notes",
            options: new() { Modal = false, Draggable = true, Maximizable = true });

        var header = host.WaitForElement("[data-part=header]");
        Assert.Equal(["Notes", "TuckUnfoldClose", "Move"],
            header.Children.Select(part => part.QuerySelector("[aria-label]")?.GetAttribute("aria-label")
                ?? part.TextContent.Trim()));
        Assert.Equal(header.FirstElementChild!.Id, host.Find("dialog").GetAttribute("aria-labelledby"));
        Assert.Empty(host.FindAll("[data-part=title], [data-part=maximize], [data-part=close]"));
    }

    [Fact]
    public async Task CustomHeader_ShouldLetTheAppMinimizeAndRestoreTheDialogOnItsGoing_WhenItIsNotMinimizable()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<BarDialog, string>("Notes", options: new() { Modal = false });
        var dialog = Dialogs.OpenDialogs.Single();

        await host.WaitForElement("[data-testid=tuck]").ClickAsync(new());
        Assert.Equal(DialogWindowState.Minimized, dialog.WindowState);
        await host.Find("[data-testid=drop-header]").ClickAsync(new());

        Assert.Equal(DialogWindowState.Normal, dialog.WindowState);
        host.WaitForAssertion(() => Assert.Equal("Notes", host.Find("[data-part=title]").TextContent));
    }

    [Fact]
    public async Task CustomHeader_ShouldRaiseWindowStateChangedUntilItLeaves_WhenTheStateChangesFromCode()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<BarDialog, string>("Notes", options: new() { Modal = false, Maximizable = true });
        var dialog = Dialogs.OpenDialogs.Single();
        host.WaitForElement("[data-testid=states]");

        // Set from code, so only the callback renders the content again.
        await host.InvokeAsync(() => dialog.WindowState = DialogWindowState.Minimized);
        host.WaitForAssertion(() => Assert.Equal("Minimized", host.Find("[data-testid=states]").TextContent));
        await host.Find("[data-testid=drop-header]").ClickAsync(new());
        await host.InvokeAsync(() => dialog.WindowState = DialogWindowState.Maximized);

        Assert.Equal(DialogWindowState.Maximized, dialog.WindowState);
        Assert.Equal("Minimized", host.Find("[data-testid=states]").TextContent);
    }

    [Fact]
    public async Task HasOpenDialogs_ShouldLeaveOutAClosingDialogAndShowTheCountOnThePage_WhenOneOpensAndCloses()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var fade = module.SetupModule("openDialog", _ => true).SetupVoid("close");
        var host = Render<DialogHost>();
        string? Count() => host.Find("[data-tb-open-dialogs]").GetAttribute("data-tb-open-dialogs");
        var before = (Dialogs.HasOpenDialogs, Count());
        _ = Dialogs.ShowAsync<BarDialog, string>("Notes", options: new() { Modal = false });
        var close = host.WaitForElement("[data-testid=close]");
        var open = (Dialogs.HasOpenDialogs, Count());

        // The fade-out is held, so the dialog is still in OpenDialogs while it closes.
        var closing = close.ClickAsync(new());
        var fading = (Dialogs.OpenDialogs.Count, Dialogs.HasOpenDialogs, Count());
        fade.SetVoidResult();
        await closing;

        Assert.Equal(((false, "0"), (true, "1"), (1, false, "0")), (before, open, fading));
    }

    [Fact]
    public async Task CustomHeader_ShouldLeaveTheWindowStateAlone_WhenTheAppClosesTheDialogItHasMinimized()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<BarDialog, string>("Notes", options: new() { Modal = false });
        var dialog = Dialogs.OpenDialogs.Single();
        var states = new List<DialogWindowState>();
        dialog.WindowStateChanged += states.Add;
        await host.WaitForElement("[data-testid=tuck]").ClickAsync(new());

        await host.Find("[data-testid=close]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Empty(Dialogs.OpenDialogs));
        Assert.Equal([DialogWindowState.Minimized], states);
    }

    [Fact]
    public async Task CustomHeader_ShouldRestoreTheDialog_WhenItsContentGoesWhileTheAppHasItMinimized()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<BarDialog, string>("Notes", options: new() { Modal = false });
        var dialog = Dialogs.OpenDialogs.Single();
        await host.WaitForElement("[data-testid=tuck]").ClickAsync(new());

        await host.Find("[data-testid=empty-header]").ClickAsync(new());

        Assert.Equal(DialogWindowState.Normal, dialog.WindowState);
    }

    [Fact]
    public async Task MoveButton_ShouldGoAway_WhenTheDialogIsMinimized()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Draggable = true, Minimizable = true });
        host.WaitForElement("[data-part=move]");

        await host.Find("[data-part=minimize]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Empty(host.FindAll("[data-part=move]")));
    }

    [Fact]
    public async Task Minimize_ShouldTellTheBrowserDialog_WhenClicked()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setState", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false, Minimizable = true });

        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal(["minimized", false], handle.VerifyInvoke("setState").Arguments));
    }

    [Fact]
    public void ShowAsync_ShouldOpenTheDialogInTheTrayAndLeaveThePageUsable_WhenItStartsMinimized()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        var handle = module.SetupModule("openDialog", _ => true);
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Minimizable = true, WindowState = DialogWindowState.Minimized });

        // It opens modeless and minimized, with nothing left to switch once it's open.
        host.WaitForAssertion(() => Assert.Equal([false, "minimized"],
            module.VerifyInvoke("openDialog").Arguments.Skip(4)));
        Assert.Empty(handle.Invocations["setState"]);
        Assert.Equal("Restore", host.Find("[data-part=minimize]").GetAttribute("aria-label"));
    }

    [Fact]
    public void ShowAsync_ShouldOpenTheDialogAtItsOwnSize_WhenItsContentHidesTheHeaderAsItStartsMinimized()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<HeaderlessDialog, string>("Notes",
            options: new() { Minimizable = true, WindowState = DialogWindowState.Minimized });

        host.WaitForAssertion(() => Assert.Equal([true, "normal"],
            module.VerifyInvoke("openDialog").Arguments.Skip(4)));
        Assert.Empty(handle.Invocations["setState"]);
    }

    [Fact]
    public void ShowAsync_ShouldOpenTheDialogMaximizedAndStillModal_WhenItStartsMaximized()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Maximizable = true, WindowState = DialogWindowState.Maximized });

        host.WaitForAssertion(() => Assert.Equal([true, "maximized"],
            module.VerifyInvoke("openDialog").Arguments.Skip(4)));
        Assert.Empty(handle.Invocations["setState"]);
        Assert.Equal("Restore", host.Find("[data-part=maximize]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Show_ShouldRefuseToOpenMinimized_WhenTheDialogIsNotMinimizable()
    {
        Assert.Throws<InvalidOperationException>(() => Dialogs.Show<GreetingDialog, string>("Notes",
            options: new() { WindowState = DialogWindowState.Minimized }));

        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task WindowStateChanged_ShouldReportEachNewState_WhenTheHeaderOrCodeChangesIt()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes",
            options: new() { Modal = false, Minimizable = true, Maximizable = true });
        var dialog = Dialogs.OpenDialogs.Single();
        var states = new List<DialogWindowState>();
        dialog.WindowStateChanged += states.Add;

        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());
        await host.InvokeAsync(() => dialog.WindowState = DialogWindowState.Normal);
        await host.InvokeAsync(() => dialog.WindowState = DialogWindowState.Normal);
        await host.Find("[data-part=maximize]").ClickAsync(new());

        Assert.Equal([DialogWindowState.Minimized, DialogWindowState.Normal, DialogWindowState.Maximized], states);
    }

    [Fact]
    public async Task WindowStateChanged_ShouldReportTheRestore_WhenHidingTheHeaderRestoresAMinimizedDialog()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<HeaderDialog, string>("Settings", options: new() { Modal = false, Minimizable = true });
        var states = new List<DialogWindowState>();
        Dialogs.OpenDialogs.Single().WindowStateChanged += states.Add;
        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());

        await host.Find("[data-testid=toggle-header]").ClickAsync(new());

        Assert.Equal([DialogWindowState.Minimized, DialogWindowState.Normal], states);
    }

    [Fact]
    public async Task Minimize_ShouldLeaveThePageUsableUntilRestored_WhenTheDialogIsModal()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setState", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Minimizable = true });
        var dialog = Dialogs.OpenDialogs.Single();

        await host.WaitForElement("[data-part=minimize]").ClickAsync(new());
        host.WaitForAssertion(() => Assert.Single(handle.Invocations));
        var minimized = Services.GetRequiredService<DialogService>().TopmostModal;
        await host.Find("[data-part=minimize]").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal([["minimized", false], ["normal", true]],
            handle.Invocations.Select(call => call.Arguments)));
        Assert.Null(minimized);
        Assert.Same(dialog, Services.GetRequiredService<DialogService>().TopmostModal);
        Assert.True(dialog.Modal);
    }

    [Fact]
    public async Task Modal_ShouldSwitchTheOpenDialogAndMoveToastsIntoIt_WhenSetFromTheReference()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setState", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false, Draggable = true });
        host.WaitForElement("[data-part=move]");

        await host.InvokeAsync(() => Dialogs.OpenDialogs.Single().Modal = true);

        host.WaitForAssertion(() => Assert.Equal(["normal", true], handle.VerifyInvoke("setState").Arguments));
        Assert.Empty(host.FindAll("[data-part=move]"));
        Assert.DoesNotContain("tb-dialog--draggable", host.Find("dialog").ClassList);
        Assert.Single(host.FindAll("dialog [data-part=toaster]"));
    }

    [Fact]
    public async Task Width_ShouldWidenTheOpenDialogAndASizeShouldClearIt_WhenSetFromTheReference()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setWidth", _ => true).SetVoidResult();
        handle.SetupVoid("resizeTo", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Width = "600px" });
        host.WaitForElement("dialog");
        var dialog = Dialogs.OpenDialogs.Single();

        await host.InvokeAsync(() => dialog.Width = "40rem");
        host.WaitForAssertion(() => Assert.Equal(["40rem"], handle.VerifyInvoke("setWidth").Arguments));
        await host.InvokeAsync(() => dialog.Size = DialogSize.Large);

        Assert.Null(dialog.Width);
        // The markup keeps the width it opened with, so a render doesn't undo what the script set.
        Assert.Contains("--_tb-dialog-width: 600px", host.Find("dialog").GetAttribute("style"));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "30rem")]
    public void Width_ShouldReachTheMarkupAndTheScript_WhenTheContentSetsItAsItStarts(bool sizeFirst, string? width)
    {
        var calls = new List<string>();
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("setWidth", _ => { calls.Add("setWidth"); return true; }).SetVoidResult();
        handle.SetupVoid("resizeTo", _ => { calls.Add("resizeTo"); return true; }).SetVoidResult();
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<WideningDialog, string>("Notes", p => p.Set(d => d.SizeFirst, sizeFirst));

        // The script gets the size before the width, and a size set last has cleared the width, so whichever was set
        // last wins.
        host.WaitForAssertion(() => Assert.Equal(["resizeTo", "setWidth"], calls));
        Assert.Equal([width], handle.Invocations["setWidth"][^1].Arguments);
        Assert.Equal(width is not null,
            host.Find("dialog").GetAttribute("style")?.Contains("--_tb-dialog-width: 30rem") == true);
    }

    [Fact]
    public void Width_ShouldCountABlankWidthAsUnset_WhenSetFromTheReference()
    {
        var dialog = Dialogs.Show<GreetingDialog, string>("Notes", options: new() { Width = "600px" });

        dialog.Width = " ";

        Assert.Null(dialog.Width);
    }

    [Theory]
    [InlineData(null, "40rem")]
    [InlineData("25rem", "25rem")]
    public void Height_ShouldSetTheDialogsHeight_WhenItsOptionsOrTheAppGiveOne(string? height, string expected)
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.Height = "40rem");
        Dialogs.Show<GreetingDialog, string>("Notes", options: new() { Height = height });

        var dialog = Render<DialogHost>().WaitForElement("dialog");

        Assert.Contains("tb-dialog--height", dialog.ClassList);
        Assert.Contains($"--_tb-dialog-height: {expected}", dialog.GetAttribute("style"));
    }

    [Fact]
    public void Height_ShouldLeaveMessageBoxesAndSizedDialogsAlone_WhenTheAppGivesOne()
    {
        Services.Configure<TrailblazorOptions>(options => options.Dialogs.Height = "40rem");
        var dialogs = Services.GetRequiredService<DialogService>();

        _ = dialogs.ConfirmAsync("Delete?", "This can't be undone.");
        var sized = dialogs.Show<GreetingDialog, string>("Notes", options: new() { Size = DialogSize.Large });

        Assert.All(dialogs.OpenDialogs, dialog => Assert.Null(dialog.Options.Height));
        Assert.Equal(2, dialogs.OpenDialogs.Count);
        Assert.Null(sized.Options.Height);
    }

    [Fact]
    public void Height_ShouldLeaveTheDialogToItsContent_WhenNoneIsGiven()
    {
        Dialogs.Show<GreetingDialog, string>("Notes");

        var dialog = Render<DialogHost>().WaitForElement("dialog");

        Assert.DoesNotContain("tb-dialog--height", dialog.ClassList);
        Assert.DoesNotContain("--_tb-dialog-height", dialog.GetAttribute("style") ?? "");
    }

    [Fact]
    public void Width_ShouldOpenTheDialogAtTheNewWidth_WhenSetBeforeItsFrameRenders()
    {
        var dialog = Dialogs.Show<GreetingDialog, string>("Notes", options: new() { Width = "600px" });
        dialog.Width = "30rem";

        var host = Render<DialogHost>();

        Assert.Contains("--_tb-dialog-width: 30rem", host.WaitForElement("dialog").GetAttribute("style"));
    }

    [Fact]
    public async Task SizeAndPosition_ShouldResizeAndMoveTheOpenDialog_WhenSetFromTheReference()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("moveTo", _ => true).SetVoidResult();
        handle.SetupVoid("resizeTo", _ => true).SetVoidResult();
        handle.SetupVoid("setState", _ => true).SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes");
        host.WaitForElement("dialog");
        var dialog = Dialogs.OpenDialogs.Single();

        await host.InvokeAsync(() =>
        {
            dialog.Size = DialogSize.Full;
            dialog.Position = DialogPosition.Top;
        });

        host.WaitForAssertion(() => Assert.Equal(["tb-dialog--medium", "tb-dialog--full"],
            handle.VerifyInvoke("resizeTo").Arguments));
        host.WaitForAssertion(() => Assert.Equal(["tb-dialog--position-center", "tb-dialog--position-top"],
            handle.VerifyInvoke("moveTo").Arguments));
        // A later render, here for turning modeless, keeps the new size and place.
        await host.InvokeAsync(() => dialog.Modal = false);
        Assert.Contains("tb-dialog--full", host.Find("dialog").ClassList);
        Assert.Contains("tb-dialog--position-top", host.Find("dialog").ClassList);
    }

    [Fact]
    public void Size_ShouldShowAtOnce_WhenTheContentSetsItAsItStarts()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<SmallDialog, string>("Notes");

        host.WaitForAssertion(() => Assert.Contains("tb-dialog--small", host.Find("dialog").ClassList));
    }

    [Fact]
    public void Content_ShouldSeeTrailblazorsSizeEnum_WhenItWritesSizeLarge()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ShowAsync<LargeButtonDialog, string>("Notes");

        host.WaitForAssertion(() => Assert.Contains("tb-button--large",
            host.FindAll("dialog button").Single(button => button.TextContent == "Save").ClassList));
        Assert.Contains("tb-dialog--medium", host.Find("dialog").ClassList);
    }

    [Fact]
    public async Task ShowDynamic_ShouldOpenTheContentTypeWithItsParametersByName_WhenGivenAType()
    {
        var host = Render<DialogHost>();
        Type chosen = typeof(GreetingDialog);

        var result = Dialogs.ShowDynamicAsync<string>(chosen, "Greeting",
            new Dictionary<string, object?> { ["name"] = "Ada" });

        Assert.Contains("Hello Ada", host.WaitForElement("dialog").TextContent);
        await host.Find("[data-testid=accept]").ClickAsync(new());
        Assert.Equal("Ada", (await result).Value);
    }

    [Fact]
    public void ShowDynamic_ShouldRefuseATypeThatIsntContentForTheResult_WhenGivenOne()
    {
        var notContent = Assert.Throws<ArgumentException>(() =>
            Dialogs.ShowDynamic<string>(typeof(string), "Greeting"));
        var otherResult = Assert.Throws<ArgumentException>(() =>
            Dialogs.ShowDynamic<bool>(typeof(GreetingDialog), "Greeting"));

        var abstractContent = Assert.Throws<ArgumentException>(() =>
            Dialogs.ShowDynamic<string>(typeof(TbDialogContent<string>), "Greeting"));

        Assert.Equal("dialog", notContent.ParamName);
        Assert.Equal("dialog", otherResult.ParamName);
        Assert.Equal("dialog", abstractContent.ParamName);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public void ShowDynamic_ShouldRefuseAValueOfTheWrongType_WhenGivenOne()
    {
        var error = Assert.Throws<ArgumentException>(() => Dialogs.ShowDynamic<string>(typeof(GreetingDialog),
            "Greeting", new Dictionary<string, object?> { ["Name"] = 42 }));
        var empty = Dialogs.ShowDynamic<string>(typeof(GreetingDialog), "Greeting",
            new Dictionary<string, object?> { ["Name"] = null });

        var missing = Assert.Throws<ArgumentException>(() => Dialogs.ShowDynamic<string>(typeof(SmallDialog),
            "Notes", new Dictionary<string, object?> { ["Lines"] = null }));

        Assert.Equal("parameters", error.ParamName);
        Assert.Contains("String", error.Message);
        Assert.Contains("Int32", missing.Message);
        Assert.Same(empty, Assert.Single(Dialogs.OpenDialogs));
    }

    [Fact]
    public void ShowDynamic_ShouldRefuseANameThatIsntAParameter_WhenGivenOne()
    {
        var error = Assert.Throws<ArgumentException>(() => Dialogs.ShowDynamic<string>(typeof(GreetingDialog),
            "Greeting", new Dictionary<string, object?> { ["Nickname"] = "Ada" }));

        Assert.Equal("parameters", error.ParamName);
        Assert.Contains("Nickname", error.Message);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public void WindowState_ShouldRefuseToMinimize_WhenTheDialogIsNotMinimizable()
    {
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Notes", options: new() { Modal = false });

        Assert.Throws<InvalidOperationException>(() =>
            Dialogs.OpenDialogs.Single().WindowState = DialogWindowState.Minimized);
    }

    [Fact]
    public async Task WindowState_ShouldMaximizeTheDialog_WhenItsContentSetsIt()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<LayoutDialog, string>("Notes", options: new() { Maximizable = true });

        await host.WaitForElement("[data-testid=maximize]").ClickAsync(new());

        Assert.Equal(DialogWindowState.Maximized, Dialogs.OpenDialogs.Single().WindowState);
        Assert.Equal("Restore", host.Find("[data-part=maximize]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Set_ShouldThrow_WhenGivenAnExpressionThatIsNotAProperty()
    {
        var parameters = new DialogParameters<GreetingDialog>();

        Assert.Throws<ArgumentException>(() => parameters.Set(d => d.Name + "!", "Ada"));
    }

    [Fact]
    public void Set_ShouldThrow_WhenGivenANestedPropertyOrOneThatIsNotAParameter()
    {
        var parameters = new DialogParameters<CountingDialog>();

        Assert.Throws<ArgumentException>(() => parameters.Set(d => d.Settings!.Theme, "dark"));
        Assert.Throws<ArgumentException>(() => parameters.Set(d => d.ParametersSet, 1));
    }

    [Fact]
    public void ShowAsync_ShouldNotReapplyAnOpenDialogsParameters_WhenAnotherDialogOpens()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<CountingDialog, bool>("Edit", p => p.Set(d => d.Settings, new Settings()));
        var editing = Dialogs.OpenDialogs.Single();
        var counter = host.FindComponent<CountingDialog>().Instance;
        var before = counter.ParametersSet;

        _ = Dialogs.ShowAsync<GreetingDialog, string>("Discard changes?");

        Assert.Equal(before, counter.ParametersSet);
        Assert.Contains(editing, Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task Dispose_ShouldCleanUpTheBrowserDialog_WhenTheHostGoesAwayWithADialogOpen()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("dispose").SetVoidResult();
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting");
        host.WaitForElement("dialog");

        await DisposeComponentsAsync();

        handle.VerifyInvoke("dispose");
    }

    [Fact]
    public async Task CloseAsync_ShouldStopCountingTheDialogAsTheTopmostModal_WhenItStartsToFadeOut()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var close = module.SetupModule("openDialog", _ => true).SetupVoid("close");
        var host = Render<DialogHost>();
        var changes = 0;
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));
        var service = Services.GetRequiredService<DialogService>();
        var accept = host.WaitForElement("[data-testid=accept]");
        Assert.Same(Dialogs.OpenDialogs.Single(), service.TopmostModal);
        service.Changed += () => changes++;

        var closing = accept.ClickAsync(new());

        Assert.Null(service.TopmostModal);
        Assert.Equal(1, changes);
        close.SetVoidResult();
        await closing;
    }

    [Fact]
    public async Task CloseAsync_ShouldListTheDialogAsClosingUntilItHasFadedOut_WhenItStartsToFadeOut()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var close = module.SetupModule("openDialog", _ => true).SetupVoid("close");
        var host = Render<DialogHost>();
        _ = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));
        var accept = host.WaitForElement("[data-testid=accept]");
        Assert.False(Assert.Single(Dialogs.OpenDialogs).IsClosing);

        var closing = accept.ClickAsync(new());

        Assert.True(Assert.Single(Dialogs.OpenDialogs).IsClosing);
        close.SetVoidResult();
        await closing;
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task CloseAsync_ShouldStillCompleteAndRemoveTheDialog_WhenTheBrowserCloseFails()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var handle = module.SetupModule("openDialog", _ => true);
        handle.SetupVoid("close").SetException(new Microsoft.JSInterop.JSException("The browser refused."));
        var host = Render<DialogHost>();
        var showing = Dialogs.ShowAsync<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));

        await Assert.ThrowsAsync<Microsoft.JSInterop.JSException>(
            () => host.WaitForElement("[data-testid=accept]").ClickAsync(new()));

        Assert.True(showing.IsCompleted);
        Assert.True((await showing).Confirmed);
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public void ConfirmAsync_ShouldBeAnAlertDialogDescribedByItsMessage_WhenCalled()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ConfirmAsync("Delete?", "This can't be undone.");

        var dialog = host.WaitForElement("dialog");
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        var description = host.Find($"#{dialog.GetAttribute("aria-describedby")}");
        Assert.Equal("This can't be undone.", description.TextContent.Trim());
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("ask")]
    [InlineData("alert")]
    public void MessageBox_ShouldHaveNoCloseButton_WhenItsOptionsDontAskForOne(string kind)
    {
        var host = Render<DialogHost>();

        Task opening = kind switch
        {
            "confirm" => Dialogs.ConfirmAsync("Delete?", "This can't be undone."),
            "ask" => Dialogs.AskAsync("Save changes?", "The report has changes.", "Save", "Don't save"),
            _ => Dialogs.AlertAsync("Saved", "The report was saved."),
        };

        host.WaitForElement("[data-part=actions] button");
        Assert.Empty(host.FindAll("[data-part=header] [data-part=close]"));
        Assert.False(opening.IsCompleted);
    }

    [Fact]
    public void ConfirmAsync_ShouldShowTheCloseButton_WhenItsOptionsAskForOne()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.ConfirmAsync("Delete?", "This can't be undone.", options: new() { CloseButton = true });

        host.WaitForElement("[data-part=header] [data-part=close]");
    }

    [Fact]
    public void PromptAsync_ShouldKeepTheCloseButton_WhenCalled()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.PromptAsync("Rename", "Name");

        host.WaitForElement("[data-part=header] [data-part=close]");
    }

    [Fact]
    public void CloseAsync_ShouldThrow_WhenTheDialogWasNotOpenedByTheService()
    {
        var cut = Render<GreetingDialog>();

        Assert.Throws<InvalidOperationException>(() => cut.Find("[data-testid=accept]").Click());
    }

    [Fact]
    public async Task Show_ShouldReturnAReferenceThatClosesTheDialogWithAValue_WhenTheCallerCloses()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting");
        host.WaitForElement("dialog");

        await host.InvokeAsync(() => dialog.CloseAsync("Bo"));

        Assert.Equal(DialogResult<string>.Ok("Bo"), await dialog.Result);
        Assert.Empty(host.FindAll("dialog"));
    }

    [Fact]
    public void Title_ShouldRenameTheOpenDialog_WhenTheCallerSetsIt()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting");
        host.WaitForElement("dialog");

        dialog.Title = "Welcome";

        host.WaitForAssertion(() => Assert.Equal("Welcome", host.Find("h2").TextContent));
    }

    [Fact]
    public void Update_ShouldRenderTheContentWithTheNewParameters_WhenTheCallerUpdatesIt()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GreetingDialog, string>("Greeting", p => p.Set(d => d.Name, "Ada"));
        host.WaitForElement("dialog");

        dialog.Update<GreetingDialog>(p => p.Set(d => d.Name, "Bo"));

        host.WaitForAssertion(() => Assert.Contains("Hello Bo", host.Find("[data-part=body]").TextContent));
        Assert.Throws<InvalidOperationException>(() => dialog.Update<HeaderDialog>(_ => { }));
    }

    [Fact]
    public void Reference_ShouldTellItsContentAndParameters_WhenOpenedAndUpdated()
    {
        var dialog = Dialogs.Show<EditableDialog, bool>("Edit", p => p.Set(d => d.Name, "Ada").Set(d => d.Note, "new"));

        dialog.Update<EditableDialog>(p => p.Set(d => d.Note, "taken"));

        Assert.Equal(typeof(EditableDialog), dialog.ContentType);
        Assert.Equal([("Name", "Ada"), ("Note", "taken")],
            dialog.Parameters.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value as string)));
    }

    [Fact]
    public async Task Update_ShouldKeepAParameterTheDialogChanged_WhenTheUpdateNamesAnother()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<EditableDialog, bool>("Edit", p => p.Set(d => d.Name, "Ada").Set(d => d.Note, "new"));
        await host.WaitForElement("[data-testid=type]").ClickAsync(new());

        dialog.Update<EditableDialog>(p => p.Set(d => d.Note, "taken"));

        host.WaitForAssertion(() => Assert.Equal("Typed / taken", host.Find("[data-part=body]").TextContent.Trim()));
    }

    [Fact]
    public async Task CloseAllAsync_ShouldCancelEveryOpenDialog_WhenCalled()
    {
        var host = Render<DialogHost>();
        var first = Dialogs.Show<GreetingDialog, string>("First");
        var second = Dialogs.Show<GreetingDialog, string>("Second");
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll("dialog").Count));

        await host.InvokeAsync(Dialogs.CloseAllAsync);

        Assert.Equal([DialogResult<string>.Cancel(), DialogResult<string>.Cancel()],
            await Task.WhenAll(first.Result, second.Result));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task Dismiss_ShouldTellTheContentTheReasonAndStayOpen_WhenTheContentKeepsItOpen()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        var content = host.WaitForComponent<GuardedDialog>();

        await host.Find("[data-part=close]").ClickAsync(new());
        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Escape));
        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Backdrop));

        Assert.Equal([DialogDismissReason.CloseButton, DialogDismissReason.Escape, DialogDismissReason.Backdrop],
            content.Instance.Asked);
        Assert.False(dialog.Result.IsCompleted);
        content.Instance.Allow = true;
        await host.Find("[data-part=close]").ClickAsync(new());
        Assert.Equal(DialogResult<bool>.Cancel(), await dialog.Result);
    }

    [Fact]
    public async Task Dismiss_ShouldCloseAsTheContentChooses_WhenTheContentClosesItSomeOtherWay()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        host.WaitForComponent<GuardedDialog>().Instance.CloseWith = true;

        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Escape));

        Assert.Equal(DialogResult<bool>.Ok(true), await dialog.Result);
    }

    [Fact]
    public async Task Dismiss_ShouldNotAskTheContentAndTurnOffTheCloseButton_WhenTheDialogIsBusy()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        var content = host.WaitForComponent<GuardedDialog>();
        content.Instance.Allow = true;
        await host.InvokeAsync(() => dialog.Busy = true);

        await host.Find("[data-part=close]").ClickAsync(new());
        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Escape));
        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Backdrop));

        Assert.Empty(content.Instance.Asked);
        Assert.False(dialog.Result.IsCompleted);
        Assert.True(host.Find("dialog").HasAttribute("data-busy"));
        Assert.Equal("true", host.Find("[data-part=close]").GetAttribute("aria-disabled"));
        await host.InvokeAsync(() => dialog.Busy = false);
        await host.Find("[data-part=close]").ClickAsync(new());
        Assert.Equal(DialogResult<bool>.Cancel(), await dialog.Result);
    }

    [Fact]
    public async Task CloseAsync_ShouldClose_WhenTheDialogIsBusy()
    {
        Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        dialog.Busy = true;

        await dialog.CloseAsync(true);

        Assert.Equal(DialogResult<bool>.Ok(true), await dialog.Result);
    }

    [Fact]
    public async Task CancelAsync_ShouldCloseWithoutAskingTheContent_WhenTheCallerCancels()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        var asked = host.WaitForComponent<GuardedDialog>().Instance.Asked;

        await host.InvokeAsync(dialog.CancelAsync);

        Assert.Equal(DialogResult<bool>.Cancel(), await dialog.Result);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task CloseAsync_ShouldLeaveTheDialogCanceled_WhenItWasCanceledFirst()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        host.WaitForComponent<GuardedDialog>();

        await host.InvokeAsync(dialog.CancelAsync);
        await host.InvokeAsync(() => dialog.CloseAsync(true));

        Assert.Equal(DialogResult<bool>.Cancel(), await dialog.Result);
    }

    [Fact]
    public async Task CloseAsync_ShouldLeaveTheDialogCanceled_WhenItComesWhileTheCancelFadesOut()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.SetupVoid("nextFrame", _ => true).SetVoidResult();
        var close = module.SetupModule("openDialog", _ => true).SetupVoid("close");
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        host.WaitForComponent<GuardedDialog>();

        var canceling = host.InvokeAsync(dialog.CancelAsync);
        await host.InvokeAsync(() => dialog.CloseAsync(true));
        close.SetVoidResult();
        await canceling;

        Assert.Equal(DialogResult<bool>.Cancel(), await dialog.Result);
    }

    [Fact]
    public async Task Dismiss_ShouldReportAFailingQuestionToTheRenderer_WhenTheContentThrows()
    {
        var host = Render<DialogHost>();
        var dialog = Dialogs.Show<GuardedDialog, bool>("Edit");
        host.WaitForComponent<GuardedDialog>().Instance.Failure = new InvalidOperationException("Saving failed.");

        await host.InvokeAsync(() => host.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Escape));

        var exception = await Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5),
            Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("Saving failed.", exception.Message);
        Assert.False(dialog.Result.IsCompleted);
    }

    [Fact]
    public async Task AlertAsync_ShouldShowOneButtonAndTheTonesIcon_WhenCalled()
    {
        var host = Render<DialogHost>();

        var alerting = Dialogs.AlertAsync("Saved", "The report is saved.", tone: Tone.Success);

        var dialog = host.WaitForElement("dialog");
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.Equal("The report is saved.", host.Find($"#{dialog.GetAttribute("aria-describedby")}").TextContent);
        Assert.Contains("tb-icon--success", host.Find("[data-part=body] [data-part=icon]").ClassList);
        var button = Assert.Single(host.FindAll("[data-part=actions] button"));
        Assert.Equal("OK", button.TextContent.Trim());
        await button.ClickAsync(new());
        await alerting;
    }

    [Fact]
    public void Description_ShouldDescribeTheDialog_WhenItsContentHasOne()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.Show<DescribedDialog, bool>("Export");

        var description = host.WaitForElement("[data-part=description]");
        host.WaitForAssertion(() => Assert.Equal(description.Id, host.Find("dialog").GetAttribute("aria-describedby")));
        Assert.Equal("Exports every page as a PDF.", description.TextContent.Trim());
        Assert.Contains("wide", description.ClassList);
        Assert.Equal("color: red", description.GetAttribute("style"));
        Assert.Equal("intro", description.GetAttribute("data-testid"));
    }

    [Fact]
    public void Title_ShouldShowTheContentsTitleInTheHeaderAndNameTheDialog_WhenItsContentHasOne()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.Show<TitledDialog, bool>("Delete Pine Hollow");

        var title = host.WaitForElement("[data-part=header] h2");
        Assert.Equal("Delete Pine Hollow (3 trips)", title.TextContent);
        Assert.Equal(title.Id, host.Find("dialog").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public async Task Title_ShouldFollowTheContentAndFallBackToTheTitle_WhenItChangesOrGoes()
    {
        var host = Render<DialogHost>();
        _ = Dialogs.Show<TitledDialog, bool>("Delete Pine Hollow");
        var content = host.WaitForComponent<TitledDialog>();

        await content.InvokeAsync(() => content.Instance.Trips = 4);
        host.WaitForAssertion(() =>
            Assert.Equal("Delete Pine Hollow (4 trips)", host.Find("[data-part=header] h2").TextContent));
        await content.InvokeAsync(() => content.Instance.Trips = null);

        host.WaitForAssertion(() => Assert.Equal("Delete Pine Hollow", host.Find("[data-part=header] h2").TextContent));
    }

    [Fact]
    public void Description_ShouldLeaveTheDialogUndescribed_WhenItsContentHasNone()
    {
        var host = Render<DialogHost>();

        _ = Dialogs.Show<GreetingDialog, string>("Greeting");

        Assert.Null(host.WaitForElement("dialog").GetAttribute("aria-describedby"));
    }

    private sealed class GuardedDialog : TbDialogContent<bool>
    {
        public List<DialogDismissReason> Asked { get; } = [];

        public bool Allow { get; set; }

        public Exception? Failure { get; set; }

        public bool? CloseWith { get; set; }

        protected override async ValueTask OnDismissAsync(DialogDismissReason reason)
        {
            Asked.Add(reason);
            if (Failure is not null)
            {
                throw Failure;
            }

            if (CloseWith is { } value)
            {
                await Dialog.CloseAsync(value);
            }
            else if (Allow)
            {
                await Dialog.CancelAsync();
            }
        }
    }

    private sealed class TitledDialog : TbDialogContent<bool>
    {
        private int? _trips = 3;

        public int? Trips
        {
            get => _trips;
            set
            {
                _trips = value;
                StateHasChanged();
            }
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (_trips is { } trips)
            {
                builder.OpenComponent<TbDialogTitle>(0);
                builder.AddComponentParameter(1, nameof(TbDialogTitle.ChildContent),
                    (RenderFragment)(title => title.AddContent(0, $"Delete Pine Hollow ({trips} trips)")));
                builder.CloseComponent();
            }
        }
    }

    private sealed class WideningDialog : TbDialogContent<string>
    {
        [Parameter]
        public bool SizeFirst { get; set; }

        protected override void OnInitialized()
        {
            if (SizeFirst)
            {
                Dialog.Size = DialogSize.Large;
                Dialog.Width = "30rem";
            }
            else
            {
                Dialog.Width = "30rem";
                Dialog.Size = DialogSize.Large;
            }
        }
    }

    private sealed class BarDialog : TbDialogContent<string>
    {
        private readonly List<DialogWindowState> _states = [];
        private bool _bar = true;
        private bool _empty;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            if (_bar)
            {
                builder.OpenComponent<TbDialogHeader>(0);
                builder.AddComponentParameter(1, nameof(TbDialogHeader.ChildContent), _empty ? null : (RenderFragment)(
                    bar =>
                    {
                        AddButton(bar, 0, "tuck", "Tuck", () => Dialog.WindowState = DialogWindowState.Minimized);
                        AddButton(bar, 10, "unfold", "Unfold", () => Dialog.WindowState = DialogWindowState.Normal);
                        AddButton(bar, 20, "close", "Close", () => Dialog.CancelAsync());
                    }));
                builder.AddComponentParameter(2, nameof(TbDialogHeader.WindowStateChanged),
                    EventCallback.Factory.Create<DialogWindowState>(this, _states.Add));
                builder.CloseComponent();
            }

            AddButton(builder, 30, "drop-header", "Drop the header", () => _bar = false);
            AddButton(builder, 40, "empty-header", "Empty the header", () => _empty = true);
            builder.OpenElement(50, "output");
            builder.AddAttribute(51, "data-testid", "states");
            builder.AddContent(52, string.Join(", ", _states));
            builder.CloseElement();
        }

        private void AddButton(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, int sequence,
            string testId, string text, Action onClick)
        {
            builder.OpenElement(sequence, "button");
            builder.AddAttribute(sequence + 1, "data-testid", testId);
            builder.AddAttribute(sequence + 2, "onclick", EventCallback.Factory.Create(this, onClick));
            builder.AddContent(sequence + 3, text);
            builder.CloseElement();
        }
    }

    private sealed class HeaderlessDialog : TbDialogContent<string>
    {
        protected override void OnInitialized() => Dialog.ShowHeader = false;
    }

    private sealed class EditableDialog : TbDialogContent<bool>
    {
        [Parameter]
        public string? Name { get; set; }

        [Parameter]
        public string? Note { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"{Name} / {Note}");
            builder.OpenElement(1, "button");
            builder.AddAttribute(2, "data-testid", "type");
            builder.AddAttribute(3, "onclick", EventCallback.Factory.Create(this, () => Name = "Typed"));
            builder.CloseElement();
        }
    }

    private sealed class DescribedDialog : TbDialogContent<bool>
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbDialogDescription>(0);
            builder.AddComponentParameter(1, nameof(TbDialogDescription.Class), "wide");
            builder.AddComponentParameter(2, nameof(TbDialogDescription.Style), "color: red");
            builder.AddAttribute(3, "data-testid", "intro");
            builder.AddComponentParameter(4, nameof(TbDialogDescription.ChildContent),
                (RenderFragment)(text => text.AddContent(0, "Exports every page as a PDF.")));
            builder.CloseComponent();
        }
    }

    private sealed class Settings
    {
        public string Theme { get; set; } = "light";
    }

    private sealed class CountingDialog : TbDialogContent<bool>
    {
        [Parameter]
        public Settings? Settings { get; set; }

        public int ParametersSet { get; private set; }

        protected override void OnParametersSet() => ParametersSet++;
    }

    private static AngleSharp.Dom.IElement MenuItem(IRenderedComponent<DialogHost> host, string menu, string text) =>
        host.FindAll($"[data-part={menu}] [role=menuitem]").Single(item => item.TextContent.Trim() == text);

    private static (string?, string?) Labels(IRenderedComponent<DialogHost> host) =>
        (host.Find("[data-part=minimize]").GetAttribute("aria-label"),
            host.Find("[data-part=maximize]").GetAttribute("aria-label"));

    private sealed class HeaderDialog : TbDialogContent<string>
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "data-testid", "toggle-header");
            builder.AddAttribute(2, "onclick",
                EventCallback.Factory.Create(this, () => Dialog.ShowHeader = !Dialog.ShowHeader));
            builder.CloseElement();
            builder.OpenElement(3, "button");
            builder.AddAttribute(4, "data-testid", "toggle-close");
            builder.AddAttribute(5, "onclick",
                EventCallback.Factory.Create(this, () => Dialog.CloseButton = !Dialog.CloseButton));
            builder.CloseElement();
        }
    }

    private sealed class SmallDialog : TbDialogContent<string>
    {
        [Parameter]
        public int Lines { get; set; }

        protected override void OnInitialized() => Dialog.Size = DialogSize.Small;
    }

    // Size.Large here must bind to Trailblazor.Size, not to a member of the content base.
    private sealed class LargeButtonDialog : TbDialogContent<string>
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbButton>(0);
            builder.AddComponentParameter(1, nameof(TbButton.Size), Size.Large);
            builder.AddComponentParameter(2, nameof(TbButton.ChildContent),
                (RenderFragment)(content => content.AddContent(0, "Save")));
            builder.CloseComponent();
        }
    }

    private sealed class LayoutDialog : TbDialogContent<string>
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "data-testid", "maximize");
            builder.AddAttribute(2, "onclick",
                EventCallback.Factory.Create(this, () => Dialog.WindowState = DialogWindowState.Maximized));
            builder.CloseElement();
        }
    }

    private sealed class BlankTitleDialog : TbDialogContent<string>
    {
        protected override string DefaultTitle => " ";
    }

    private sealed class TrailNotesDialog : TbDialogContent<string>
    {
        protected override string DefaultTitle => "Trail notes";
    }

    private sealed class NoticeDialog : TbDialogContent
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "data-testid", "accept");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, Dialog.ConfirmAsync));
            builder.CloseElement();
            builder.OpenElement(3, "button");
            builder.AddAttribute(4, "data-testid", "cancel");
            builder.AddAttribute(5, "onclick", EventCallback.Factory.Create(this, Dialog.CancelAsync));
            builder.CloseElement();
        }
    }

    // Content with unsaved work, which keeps the app on its page as Blazor's NavigationLock lets it.
    private sealed class UnsavedDialog : TbDialogContent<string>
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<Microsoft.AspNetCore.Components.Routing.NavigationLock>(0);
            builder.AddComponentParameter(1, "OnBeforeInternalNavigation", EventCallback.Factory.Create(this,
                (Microsoft.AspNetCore.Components.Routing.LocationChangingContext context) =>
                    context.PreventNavigation()));
            builder.CloseComponent();
        }
    }

    private sealed class GreetingDialog : TbDialogContent<string>
    {
        [Parameter]
        public string? Name { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"Hello {Name}");
            builder.OpenElement(1, "button");
            builder.AddAttribute(2, "data-testid", "accept");
            builder.AddAttribute(3, "onclick", EventCallback.Factory.Create(this, () => Dialog.CloseAsync(Name ?? "")));
            builder.CloseElement();
        }
    }
}

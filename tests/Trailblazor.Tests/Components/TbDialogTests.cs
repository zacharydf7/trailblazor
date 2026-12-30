using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDialogTests : BunitContext
{
    public TbDialogTests() => this.AddTrailblazor();

    private IDialogService Dialogs => Services.GetRequiredService<IDialogService>();

    [Fact]
    public void Open_ShouldRenderTheDialogWhereItIsWithThePagesCascade_WhenTrue()
    {
        var host = Render<DialogHost>();

        var cut = Render<CascadingValue<string>>(parameters => parameters.Add(value => value.Value, "Ada")
            .AddChildContent<TbDialog>(dialog => dialog.Add(d => d.Open, true).Add(d => d.Title, "Rename")
                .Add(d => d.ChildContent, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<CascadeReader>(0);
                    builder.CloseComponent();
                }))));

        Assert.Equal("Rename", cut.Find("dialog h2").TextContent);
        Assert.Equal("Hello Ada", cut.Find("[data-part=body]").TextContent.Trim());
        Assert.Equal("Rename", Assert.Single(Dialogs.OpenDialogs).Title);
        Assert.Empty(host.FindAll("dialog"));
    }

    [Fact]
    public void Render_ShouldRenderTheDialogClosedForItsCloseButtonToClose_WhenThePageIsStaticAndItHasAnId()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Title, "Returns")
            .AddUnmatched("id", "returns-dialog").AddChildContent("Returns are free for a month."));

        var dialog = cut.Find("dialog#returns-dialog");
        Assert.False(dialog.HasAttribute("open"));
        Assert.Equal("Returns", dialog.QuerySelector("h2")!.TextContent);
        var close = dialog.QuerySelector("[data-part=close]")!;
        Assert.Equal(("close", "returns-dialog"), (close.GetAttribute("command"), close.GetAttribute("commandfor")));
        Assert.Equal("any", dialog.GetAttribute("closedby"));
        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Theory]
    [InlineData(true, false, "closerequest")]
    [InlineData(false, true, "none")]
    [InlineData(false, false, "none")]
    public void Render_ShouldLetTheBrowserDismissAsTheOptionsSay_WhenThePageIsStatic(bool escape, bool backdrop,
        string closedBy)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Title, "Returns")
            .Add(d => d.Options, new DialogOptions { DismissOnEscape = escape, DismissOnBackdrop = backdrop })
            .AddUnmatched("id", "returns-dialog"));

        Assert.Equal(closedBy, cut.Find("dialog").GetAttribute("closedby"));
    }

    [Fact]
    public void Render_ShouldFollowTheTitle_WhenItChangesWhileTheDialogIsRenderedClosed()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Title, "Loading")
            .AddUnmatched("id", "returns-dialog"));

        cut.Render(parameters => parameters.Add(d => d.Title, "Returns"));

        Assert.Equal("Returns", cut.Find("dialog h2").TextContent);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Render_ShouldRenderNothing_WhenClosedAndInteractiveOrWithoutAnId(bool interactive, bool hasId)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));

        var cut = Render<TbDialog>(parameters =>
        {
            parameters.Add(d => d.Title, "Returns");
            if (hasId)
            {
                parameters.AddUnmatched("id", "returns-dialog");
            }
        });

        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void Render_ShouldTakeItsOwnLabelsOverTheOptions_WhenBothGiveThem()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions { Labels = new() { Close = "Dismiss" } })
            .Add(d => d.Labels, new DialogLabels { Close = "Shut" }));

        Assert.Equal("Shut", cut.Find("[data-part=close]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Open_ShouldTakeItsOwnModalSizeWidthAndHeightOverTheOptions_WhenBothGiveThem()
    {
        Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions
            {
                Modal = true, Size = DialogSize.Small, Width = "10rem", Height = "10rem",
            })
            .Add(d => d.Modal, false).Add(d => d.Size, DialogSize.Large).Add(d => d.Width, "40rem")
            .Add(d => d.Height, "30rem"));

        var options = Assert.Single(Dialogs.OpenDialogs).Options;
        Assert.Equal((false, DialogSize.Large, "40rem", "30rem"),
            (options.Modal, options.Size, options.Width, options.Height));
    }

    [Fact]
    public void Open_ShouldFollowTheOptions_WhenModalSizeWidthAndHeightAreUnset()
    {
        Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions
            {
                Modal = false, Size = DialogSize.Small, Width = "10rem", Height = "20rem",
            }));

        var options = Assert.Single(Dialogs.OpenDialogs).Options;
        Assert.Equal((false, DialogSize.Small, "10rem", "20rem"),
            (options.Modal, options.Size, options.Width, options.Height));
    }

    [Fact]
    public void Render_ShouldAddPartClasses_WhenTheOptionsHaveClasses()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions
            {
                Minimizable = true, Maximizable = true,
                Classes = new()
                {
                    Dialog = "my-dialog", Header = "my-header", Title = "my-title", WindowButton = "my-window",
                    Close = "my-close", Body = "my-body",
                },
            }));

        Assert.Contains("my-dialog", cut.Find("[data-part=dialog]").ClassList);
        Assert.Contains("my-header", cut.Find("[data-part=header]").ClassList);
        Assert.Contains("my-title", cut.Find("[data-part=title]").ClassList);
        Assert.Contains("my-window", cut.Find("[data-part=minimize]").ClassList);
        Assert.Contains("my-window", cut.Find("[data-part=maximize]").ClassList);
        Assert.Contains("my-close", cut.Find("[data-part=close]").ClassList);
        Assert.Contains("my-body", cut.Find("[data-part=body]").ClassList);
    }

    [Fact]
    public void Open_ShouldCloseTheDialogWithoutRaisingOpenChanged_WhenTheParentSetsItFalse()
    {
        var changes = new List<bool>();
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.OpenChanged, (bool open) => changes.Add(open)));

        cut.Render(parameters => parameters.Add(d => d.Open, false));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        Assert.Empty(Dialogs.OpenDialogs);
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Open_ShouldOpenANewDialogWithoutRaisingOpenChanged_WhenSetTrueAgainWhileTheDialogFadesOut()
    {
        // The browser's close waits for the fade, so it stays pending until the test finishes it.
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.Mode = JSRuntimeMode.Loose;
        var handle = module.SetupModule("openDialog", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var fading = handle.SetupVoid("close");
        var changes = new List<bool>();
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.OpenChanged, (bool open) => changes.Add(open)));
        var first = (DialogReference<bool>)Assert.Single(Dialogs.OpenDialogs);

        cut.Render(parameters => parameters.Add(d => d.Open, false));
        cut.Render(parameters => parameters.Add(d => d.Open, true));
        await cut.InvokeAsync(fading.SetVoidResult);
        await first.Result;

        cut.WaitForAssertion(() => Assert.NotSame(first, Assert.Single(Dialogs.OpenDialogs)));
        Assert.Single(cut.FindAll("dialog"));
        Assert.Empty(changes);
    }

    [Fact]
    public async Task Dispose_ShouldNotOpenANewDialog_WhenTheComponentGoesAwayWhileItsReopenWaitsForTheFade()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.Mode = JSRuntimeMode.Loose;
        var handle = module.SetupModule("openDialog", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var fading = handle.SetupVoid("close");
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename"));
        var first = (DialogReference<bool>)Assert.Single(Dialogs.OpenDialogs);
        cut.Render(parameters => parameters.Add(d => d.Open, false));
        cut.Render(parameters => parameters.Add(d => d.Open, true));

        await DisposeComponentsAsync();
        await cut.InvokeAsync(fading.SetVoidResult);
        await first.Result;

        Assert.Empty(Dialogs.OpenDialogs);
    }

    [Fact]
    public async Task CloseButton_ShouldRaiseOpenChangedWithFalse_WhenTheUserDismissesTheDialog()
    {
        var changes = new List<bool>();
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.OpenChanged, (bool open) => changes.Add(open)));

        await cut.Find("[data-part=close]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Equal([false], changes));
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void Title_ShouldShowTheTitleContentAndFallBack_WhenItIsAddedAndRemoved()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Share report")
            .AddChildContent<TbDialogTitle>(title => title.AddChildContent("<b>Share</b> report")));
        cut.WaitForAssertion(() => Assert.Equal("<b>Share</b> report", cut.Find("[data-part=header] h2").InnerHtml));

        cut.Render(parameters => parameters.Add(d => d.ChildContent, (RenderFragment)(_ => { })));

        cut.WaitForAssertion(() => Assert.Equal("Share report", cut.Find("[data-part=header] h2").InnerHtml));
    }

    [Fact]
    public void HeaderActions_ShouldShowBetweenTheTitleAndTheCloseButton_WhenAddedAndRemoved()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Replace lists")
            .AddChildContent<TbDialogHeaderActions>(actions => actions.AddChildContent("<button>Help</button>")));

        cut.WaitForAssertion(() => Assert.Equal(["title", "header-actions", "close"],
            cut.FindAll("[data-part=header] > *").Select(part => part.GetAttribute("data-part"))));
        var title = cut.Find("[data-part=title]");
        Assert.Equal(title.Id, cut.Find("dialog").GetAttribute("aria-labelledby"));
        Assert.Equal("Replace lists", title.TextContent);
        cut.Render(parameters => parameters.Add(d => d.ChildContent, (RenderFragment)(_ => { })));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-part=header-actions]")));
    }

    [Fact]
    public void Title_ShouldShowTheNewTitle_WhenTheContentSwapsOneTitleForAnother()
    {
        RenderFragment Title(string text) => builder =>
        {
            builder.OpenComponent<TbDialogTitle>(0);
            builder.SetKey(text);
            builder.AddComponentParameter(1, nameof(TbDialogTitle.ChildContent),
                (RenderFragment)(title => title.AddMarkupContent(0, $"<b>{text}</b> report")));
            builder.CloseComponent();
        };
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Report")
            .Add(d => d.ChildContent, Title("Draft")));
        cut.WaitForAssertion(() => Assert.Equal("Draft", cut.Find("[data-part=header] h2 b").TextContent));

        cut.Render(parameters => parameters.Add(d => d.ChildContent, Title("Final")));

        cut.WaitForAssertion(() => Assert.Equal("Final", cut.Find("[data-part=header] h2 b").TextContent));
    }

    [Fact]
    public void HeaderActions_ShouldShowTheNewActions_WhenTheContentSwapsOneSetForAnother()
    {
        RenderFragment Actions(string label) => builder =>
        {
            builder.OpenComponent<TbDialogHeaderActions>(0);
            builder.SetKey(label);
            builder.AddComponentParameter(1, nameof(TbDialogHeaderActions.ChildContent),
                (RenderFragment)(actions => actions.AddMarkupContent(0, $"<button>{label}</button>")));
            builder.CloseComponent();
        };
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Notes")
            .Add(d => d.ChildContent, Actions("Edit")));
        cut.WaitForAssertion(() => Assert.Equal("Edit", cut.Find("[data-part=header-actions]").TextContent));

        cut.Render(parameters => parameters.Add(d => d.ChildContent, Actions("Save")));

        cut.WaitForAssertion(() => Assert.Equal("Save", cut.Find("[data-part=header-actions]").TextContent));
    }

    [Fact]
    public void HeaderActions_ShouldShowNothing_WhenTheHeaderIsHidden()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Replace lists")
            .Add(d => d.Options, new DialogOptions { ShowHeader = false })
            .AddChildContent<TbDialogHeaderActions>(actions => actions.AddChildContent("<button>Help</button>")));

        cut.WaitForElement("dialog");

        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public async Task CloseButton_ShouldKeepTheDialogOpen_WhenCanDismissRefuses()
    {
        var asked = new List<DialogDismissReason>();
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.CanDismiss, reason =>
            {
                asked.Add(reason);
                return Task.FromResult(false);
            }));

        await cut.Find("[data-part=close]").ClickAsync(new());

        Assert.Equal([DialogDismissReason.CloseButton], asked);
        Assert.Single(cut.FindAll("dialog"));
    }

    [Fact]
    public async Task Busy_ShouldKeepTheDialogOpenWithoutAskingCanDismiss_WhenTheUserDismissesIt()
    {
        var (asked, changes) = (0, new List<bool>());
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Busy, true).Add(d => d.OpenChanged, (bool open) => changes.Add(open))
            .Add(d => d.CanDismiss, _ =>
            {
                asked++;
                return Task.FromResult(true);
            }));

        await cut.Find("[data-part=close]").ClickAsync(new());
        await cut.InvokeAsync(() => cut.FindComponent<DialogFrame>().Instance.Dismiss(DialogDismissReason.Escape));

        Assert.Equal((0, 0), (asked, changes.Count));
        Assert.True(cut.Find("dialog").HasAttribute("data-busy"));
        cut.Render(parameters => parameters.Add(d => d.Busy, false));
        Assert.False(cut.Find("dialog").HasAttribute("data-busy"));
        await cut.Find("[data-part=close]").ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Equal([false], changes));
    }

    [Fact]
    public async Task Busy_ShouldCarryOverToTheNewDialog_WhenTheParentOpensItAgainWhileTheOldOneFadesOut()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/dialog.js");
        module.Mode = JSRuntimeMode.Loose;
        var handle = module.SetupModule("openDialog", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var fading = handle.SetupVoid("close");
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Busy, true));
        var first = (DialogReference<bool>)Assert.Single(Dialogs.OpenDialogs);

        cut.Render(parameters => parameters.Add(d => d.Open, false));
        cut.Render(parameters => parameters.Add(d => d.Open, true));
        await cut.InvokeAsync(fading.SetVoidResult);
        await first.Result;

        cut.WaitForAssertion(() => Assert.NotSame(first, Assert.Single(Dialogs.OpenDialogs)));
        Assert.True(Dialogs.OpenDialogs[0].Busy);
    }

    [Fact]
    public void Busy_ShouldStillLetTheParentCloseTheDialog_WhenOpenTurnsFalse()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Busy, true));

        cut.Render(parameters => parameters.Add(d => d.Open, false));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
    }

    [Fact]
    public async Task CloseButton_ShouldCountARefusalButNoFailure_WhenCanDismissRefusesADialogWithATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions { TelemetryName = "rename-trail" })
            .Add(d => d.CanDismiss, _ => Task.FromResult(false)));

        await cut.Find("[data-part=close]").ClickAsync(new());

        Assert.Equal(["refuse"], telemetry.Used("rename-trail").Select(use => use.Action));
        Assert.Empty(telemetry.Failed("rename-trail"));
        Assert.Empty(telemetry.DialogClosed("rename-trail"));
    }

    [Fact]
    public void Title_ShouldRenameTheOpenDialog_WhenTheParentChangesIt()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename"));

        cut.Render(parameters => parameters.Add(d => d.Title, "Rename report"));

        cut.WaitForAssertion(() => Assert.Equal("Rename report", cut.Find("h2").TextContent));
    }

    [Fact]
    public void Render_ShouldPutTheOptionsOnTheDialog_WhenGivenThem()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename")
            .Add(d => d.Options, new DialogOptions { Modal = false, Size = DialogSize.Large }));

        Assert.Contains("tb-dialog--large", cut.Find("dialog").ClassList);
    }

    [Fact]
    public async Task Dispose_ShouldCloseTheDialog_WhenTheComponentGoesAway()
    {
        var cut = Render<TbDialog>(parameters => parameters.Add(d => d.Open, true).Add(d => d.Title, "Rename"));

        await DisposeComponentsAsync();

        Assert.Empty(Dialogs.OpenDialogs);
        cut.Dispose();
    }

    private sealed class CascadeReader : ComponentBase
    {
        [CascadingParameter]
        private string? Name { get; set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) =>
            builder.AddContent(0, $"Hello {Name}");
    }

    [Fact]
    public void Actions_ShouldPutTheStartContentBeforeTheButtons_WhenGivenStart()
    {
        var cut = Render<TbDialogActions>(parameters => parameters
            .Add(actions => actions.Start, "<span role=\"status\">Saved</span>")
            .AddChildContent("<button>Close</button>"));

        var start = cut.Find("[data-part=actions] > [data-part=actions-start]:first-child");
        Assert.Equal("Saved", start.TextContent);
        Assert.NotNull(cut.Find("[data-part=actions-start] + button"));
    }

    [Fact]
    public void Actions_ShouldRenderNoStartOrMessage_WhenGivenNeither()
    {
        var cut = Render<TbDialogActions>(parameters => parameters.AddChildContent("<button>Close</button>"));

        Assert.Empty(cut.FindAll("[data-part=actions-start], [data-part=actions-message]"));
    }

    [Fact]
    public void Actions_ShouldPutTheMessageBeforeTheRest_WhenGivenAMessage()
    {
        var cut = Render<TbDialogActions>(parameters => parameters
            .Add(actions => actions.Message, "<p role=\"alert\">Not saved</p>")
            .Add(actions => actions.Start, "<span role=\"status\">Offline</span>")
            .AddChildContent("<button>Close</button>"));

        Assert.Equal("Not saved", cut.Find("[data-part=actions-message]:first-child").TextContent);
        Assert.NotNull(cut.Find("[data-part=actions-message] + [data-part=actions-start] + button"));
    }
}
